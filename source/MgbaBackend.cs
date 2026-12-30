using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Security.Cryptography;

namespace RedBlue;

// Runs the bundled libretro core in an isolated process. ROMs are read only.
public static class MgbaBackend
{
    static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    static readonly Lazy<HashSet<string>> SupportedIds=new(()=>
    {
        using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,
            "backend","mgba","red-guarded-timing.json")));
        return doc.RootElement.EnumerateObject().Select(p=>p.Name).ToHashSet(StringComparer.Ordinal);
    });
    public static bool Supports(string id)=>SupportedIds.Value.Contains(id);
    public static void ValidateRom(string path)
    {
        using var f=File.OpenRead(path);
        if(!Convert.ToHexString(SHA256.HashData(f)).Equals(
            "E2A2D8ADA23839486F34C13E920B6886D45BA1319788AEDF872CC714BB45F6E1",StringComparison.Ordinal))
            throw new IOException("Red mGBA capture supports the verified B24J_00 ROM only.");
    }
    static string Num(double n)=>n.ToString("0.######",Inv);
    static async Task<double> Peak(string ff,string input,string filter,CancellationToken ct)
    {
        var si=new ProcessStartInfo(ff){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
        foreach(var a in new[]{"-nostdin","-hide_banner","-nostats","-v","info","-i",input,
            "-af",filter+",astats=metadata=0:reset=0","-f","null","-"})si.ArgumentList.Add(a);
        using var p=Process.Start(si)??throw new IOException("FFmpeg failed to start");
        var err=p.StandardError.ReadToEndAsync();var stdout=p.StandardOutput.ReadToEndAsync();
        using var reg=ct.Register(()=>{try{if(!p.HasExited)p.Kill(true);}catch{}});
        await p.WaitForExitAsync(ct);string text=await err;await stdout;
        if(p.ExitCode!=0)throw new IOException("FFmpeg analysis failed: "+string.Join(" ",text.Split('\n').Where(x=>x.Contains("Error")||x.Contains("unavailable")).TakeLast(3)));
        int pos=text.LastIndexOf("Overall",StringComparison.Ordinal);
        var m=Regex.Match(pos>=0?text[pos..]:text,@"Peak level dB:\s*([-+\d.]+)");
        if(!m.Success||!double.TryParse(m.Groups[1].Value,NumberStyles.Float,Inv,out var peak))
            throw new IOException("Audio peak could not be measured");
        return peak;
    }
    public static async Task<RenderQuality> Render(Track t,string output,Settings cfg,int loops,double fade,
        double? target,CancellationToken ct,bool preserveNative)
    {
        string dir=Path.Combine(AppContext.BaseDirectory,"backend","mgba");
        string python=Path.Combine(dir,"python","python.exe"), script=Path.Combine(dir,"capture_red_isolated.py");
        string core=Path.Combine(dir,"mgba_libretro.dll"), timing=Path.Combine(dir,"red-guarded-timing.json");
        if(!File.Exists(python)||!File.Exists(core)||!File.Exists(timing))throw new IOException("mGBA backend is missing");
        if(!Supports(t.Id))throw new IOException("Red ID excluded or unsupported: "+t.Id);
        int id=int.Parse(t.Id,Inv);
        using var doc=JsonDocument.Parse(File.ReadAllText(timing));
        if(!doc.RootElement.TryGetProperty(t.Id,out var entry))throw new IOException("Unsupported red song ID: "+t.Id);
        bool loop=entry.GetProperty("loop_seconds").GetDouble()>=0;
        // One-shots keep the natural captured ending even in target mode.
        // fade remains a capture-tail duration; no amplitude fade is applied.
        if(!loop){target=null;loops=0;}
        string unique=output+"."+Guid.NewGuid().ToString("N"), capture=unique+".capture", staged=unique+".wav";
        string raw=Path.Combine(capture,"native.wav");
        try
        {
            var args=new List<string>{script,Path.GetFullPath(t.ContainerPath),core,id.ToString(Inv),capture,
                "--timing",timing,"--passes",(loops+1).ToString(Inv),"--tail",Num(fade)};
            if(target.HasValue)args.AddRange(["--target",Num(target.Value)]);
            try{await Audio.Run(python,args,ct,dir);}
            catch(IOException e) when(t.Id=="0032" && (loops>0 || target.HasValue))
            {throw new IOException("Red 0032: the game may fade the player before the requested repeat. Use one pass or a shorter target; missing audio is not reconstructed. "+e.Message,e);}
            using var captureMeta=JsonDocument.Parse(File.ReadAllText(Path.Combine(capture,"capture.json")));
            var diagnostics=captureMeta.RootElement;
            string? stop=diagnostics.GetProperty("stop").GetString();
            if(stop is not ("timed_native_capture" or "target_player_stopped"))
                throw new IOException("Red capture stopped unexpectedly: "+stop);
            var info=Audio.Probe(raw);
            if(info.Rate!=65536 || info.Channels!=2 || info.Bits!=16 ||
                diagnostics.GetProperty("frames").GetInt64()!=info.Frames ||
                diagnostics.GetProperty("rate").GetInt32()!=info.Rate ||
                diagnostics.GetProperty("captured_audio_stats").GetProperty("empty_video_frames").GetInt32()!=0)
                throw new IOException("Red capture sample accounting failed.");
            if(loop)
            {
                // Match the exact CLI decimal arguments and Python round-to-even.
                double tailPassed=double.Parse(Num(fade),Inv);
                double end=entry.GetProperty("end_seconds").GetDouble();
                double start=entry.GetProperty("loop_seconds").GetDouble();
                double duration=target.HasValue?double.Parse(Num(target.Value),Inv):
                    end+(end-start)*Math.Max(0,loops)+tailPassed;
                long expected=checked((long)Math.Round(duration*info.Rate,MidpointRounding.ToEven));
                if(stop!="timed_native_capture" || !diagnostics.GetProperty("require_timed_loop").GetBoolean() ||
                    diagnostics.GetProperty("requested_samples").GetInt64()!=expected || info.Frames<expected)
                    throw new IOException($"Red loop capture incomplete: {stop}, {info.Frames}/{expected} samples.");
            }
            double seconds=info.Frames/(double)info.Rate;
            if(target.HasValue)seconds=Math.Min(seconds,target.Value);
            if(seconds<=0||seconds>1800)throw new IOException("Invalid capture length");
            string filter="atrim=end="+Num(seconds)+",highpass=f=5:p=2,aresample=44100:resampler=soxr:precision=28:osf=s32";
            if(loop&&cfg.LoopMode!="Original")
            {
                double d=Math.Min(fade,seconds);
                filter+=",afade=t=out:st="+Num(seconds-d)+":d="+Num(d);
            }
            // The shared build lacks the highpass/SOXR filters used by the approved capture chain.
            string ff=Audio.FindRedFfmpeg();
            double peak=await Peak(ff,raw,filter,ct);
            if(peak>=-0.01)filter+=",volume="+Num(-Math.Max(0,peak+1))+"dB";
            await Audio.Run(ff,["-nostdin","-v","error","-xerror","-n","-i",raw,"-map_metadata","-1",
                "-af",filter,"-c:a","pcm_s24le",staged],ct);
            var q=Audio.Measure(staged);
            if(q.Rms<0.00056||q.Clipped>0)throw new IOException("mGBA output failed audio quality checks");
            string? saved=null;
            if(preserveNative)
            {
                if(string.IsNullOrWhiteSpace(cfg.Output))throw new IOException("Output folder is missing");
                string folder=Path.Combine(cfg.Output,"PCM_Original");
                Directory.CreateDirectory(folder);
                saved=Path.Combine(folder,"Red_"+t.Id+"_"+Guid.NewGuid().ToString("N")+".wav");
                File.Copy(raw,saved,false);
            }
            File.Move(staged,output,false);
            return new(q.Seconds,20*Math.Log10(Math.Max(q.Peak,1e-12)),20*Math.Log10(Math.Max(q.Rms,1e-12)),-1,q.Clipped,saved,loop,diagnostics.Clone());
        }
        finally
        {
            foreach(string f in new[]{staged,raw,Path.Combine(capture,"capture.json")})
                try{if(File.Exists(f))File.Delete(f);}catch{}
            try{if(Directory.Exists(capture))Directory.Delete(capture,false);}catch{}
        }
    }
}
