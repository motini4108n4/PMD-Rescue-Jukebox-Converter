using System.Diagnostics;
using System.Text;

namespace RedBlue;

public record RenderQuality(double Seconds, double PeakDbfs, double RmsDbfs, double LongestSilenceSeconds, long ClippedSamples, string? NativePcm=null, bool? IsLoop=null, System.Text.Json.JsonElement? CaptureDiagnostics=null);

public static class Backend
{
    record Wave(long Offset, long Bytes, int Kind, int Rate, int Channels, int Bits)
    {
        public int FrameBytes => Channels * (Bits / 8);
        public long Frames => Bytes / FrameBytes;
        public double Seconds => Frames / (double)Rate;
    }

    static Wave ReadWave(string path)
    {
        using var r=new BinaryReader(File.OpenRead(path));
        string Text(int n)=>Encoding.ASCII.GetString(r.ReadBytes(n));
        if(Text(4)!="RIFF") throw new InvalidDataException("RIFF required");
        r.ReadUInt32(); if(Text(4)!="WAVE") throw new InvalidDataException("WAVE required");
        int kind=0,rate=0,ch=0,bits=0,align=0; long data=-1,bytes=0;
        while(r.BaseStream.Position+8<=r.BaseStream.Length)
        {
            string id=Text(4); uint n=r.ReadUInt32(); long start=r.BaseStream.Position, next=start+n+(n&1);
            if(next>r.BaseStream.Length+1) throw new InvalidDataException("Truncated WAV");
            if(id=="fmt " && n>=16)
            {kind=r.ReadUInt16();ch=r.ReadUInt16();rate=r.ReadInt32();r.ReadUInt32();align=r.ReadUInt16();bits=r.ReadUInt16();}
            if(id=="data") {data=start;bytes=n;}
            r.BaseStream.Position=next;
        }
        if(!((kind==1 && bits==16)||(kind==3 && bits==32)) || ch is <1 or >2 || rate is <8000 or >192000 ||
            align!=ch*bits/8 || data<0 || bytes%align!=0) throw new InvalidDataException("Unsupported backend WAV format");
        return new(data,bytes,kind,rate,ch,bits);
    }

    static async Task<long?> RunHost(Track t,string raw,int loops,double fade,CancellationToken ct)
    {
        string exe=Path.Combine(AppContext.BaseDirectory,"backend","RedBlue.VgHost.exe");
        if(!File.Exists(exe)) throw new IOException("VG Music Studio backend is missing: "+exe);
        if(t.Format is not ("MP2K" or "SDAT/SSEQ")) throw new IOException("Unsupported format: "+t.Format);
        if(!File.Exists(t.ContainerPath)) throw new IOException("ROM is missing: "+t.ContainerPath);
        int index=t.Game=="Red" ? int.Parse(t.Id) : t.SequenceIndex;
        if(index<0 || (t.Game=="Blue" && (t.ContainerOffset<0 || t.ContainerSize<48)))
            throw new InvalidDataException("Invalid sequence reference");
        var psi=new ProcessStartInfo(exe) {UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,
            RedirectStandardOutput=true,WorkingDirectory=Path.GetDirectoryName(exe)!};
        foreach(var a in new[]{t.Game,Path.GetFullPath(t.ContainerPath),index.ToString(),Path.GetFullPath(raw),
            t.ContainerOffset.ToString(),t.ContainerSize.ToString(),loops.ToString(),
            ((int)Math.Clamp(fade*1000,20,60000)).ToString()}) psi.ArgumentList.Add(a);
        ct.ThrowIfCancellationRequested();
        using var process=Process.Start(psi) ?? throw new IOException("Backend failed to start");
        var stderr=process.StandardError.ReadToEndAsync(); var stdout=process.StandardOutput.ReadToEndAsync();
        using var registration=ct.Register(()=>{try {if(!process.HasExited) process.Kill(entireProcessTree:true);} catch {}});
        try {await process.WaitForExitAsync(ct);}
        catch(OperationCanceledException)
        {
            try {if(!process.HasExited) process.Kill(entireProcessTree:true);} catch {}
            await process.WaitForExitAsync(CancellationToken.None);
            await stderr; await stdout;
            throw;
        }
        string error=await stderr; string report=await stdout;
        if(process.ExitCode!=0) throw new IOException("VG backend: "+error.Trim());
        var m=System.Text.RegularExpressions.Regex.Match(report,@"(?m)^PMD_ELAPSED_LOOPS=(\d+)\s*$");
        return m.Success && long.TryParse(m.Groups[1].Value,out var value)?value:null;
    }

    // Converts only the backend's samples to PCM16. Target mode can shorten and fade a render.
    static RenderQuality Normalize(string input,Stream output,double? target,double fade,CancellationToken ct)
    {
        var f=ReadWave(input); long frames=target.HasValue ? Math.Min(f.Frames,(long)Math.Round(target.Value*f.Rate)) : f.Frames;
        if(frames<=0 || frames>1800L*f.Rate) throw new InvalidDataException("Render exceeds 30 minutes or is empty");
        long bytes=checked(frames*f.Channels*2); if(bytes>uint.MaxValue-36) throw new InvalidDataException("WAV too large");
        using var r=new BinaryReader(new FileStream(input,FileMode.Open,FileAccess.Read,FileShare.Read,1<<20));
        r.BaseStream.Position=f.Offset;
        using var w=new BinaryWriter(output,Encoding.ASCII,leaveOpen:true);
        void Text(string s)=>w.Write(Encoding.ASCII.GetBytes(s));
        Text("RIFF");w.Write((uint)(36+bytes));Text("WAVEfmt ");w.Write(16);w.Write((ushort)1);w.Write((ushort)f.Channels);
        w.Write(f.Rate);w.Write(f.Rate*f.Channels*2);w.Write((ushort)(f.Channels*2));w.Write((ushort)16);Text("data");w.Write((uint)bytes);
        double sum=0,peak=0,windowSum=0,longest=0; long clipped=0,windowSamples=0,silentFrames=0;
        long windowFrames=Math.Max(1,f.Rate/10), fadeFrames=target.HasValue ? Math.Min(frames,(long)(fade*f.Rate)) : 0;
        for(long i=0;i<frames;i++)
        {
            if((i&16383)==0) ct.ThrowIfCancellationRequested();
            double gain=fadeFrames>0 && i>=frames-fadeFrames ? (frames-1-i)/(double)fadeFrames : 1;
            for(int ch=0;ch<f.Channels;ch++)
            {
                double x=f.Kind==3 ? r.ReadSingle() : r.ReadInt16()/32768.0;
                if(!double.IsFinite(x)) throw new InvalidDataException("Non-finite audio sample");
                x*=gain; if(x>=1 || x< -1) clipped++;
                short v=(short)Math.Clamp((int)Math.Round(x*32768),-32768,32767); w.Write(v);
                double y=v/32768.0; peak=Math.Max(peak,Math.Abs(y));sum+=y*y;windowSum+=y*y;windowSamples++;
            }
            if((i+1)%windowFrames==0 || i+1==frames)
            {
                long used=(i%windowFrames)+1;
                if(Math.Sqrt(windowSum/windowSamples)<0.001) {silentFrames+=used;longest=Math.Max(longest,silentFrames/(double)f.Rate);}
                else silentFrames=0;
                windowSum=0;windowSamples=0;
            }
        }
        double rms=Math.Sqrt(sum/(frames*f.Channels));
        if(rms<Math.Pow(10,-65.0/20)) throw new InvalidDataException("Backend output is silent or too quiet");
        return new(frames/(double)f.Rate,20*Math.Log10(Math.Max(peak,1e-12)),20*Math.Log10(rms),longest,clipped);
    }

    public static async Task<RenderQuality> Render(Track t,string output,Settings cfg,CancellationToken ct,bool preserveNative=false)
    {
        if(File.Exists(output)) throw new IOException("Existing output protected: "+output);
        string raw=output+"."+Guid.NewGuid().ToString("N")+".raw.wav";
        bool created=false;
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromMinutes(10));
        try
        {
            string key=t.Game+":"+t.Id;
            int passes=cfg.LoopMode=="Per track" ? cfg.TrackRepeats.GetValueOrDefault(key,cfg.Repeats) : cfg.Repeats;
            int loops=cfg.LoopMode is "Original" or "Target" ? 0 : Math.Clamp(passes-1,0,31);
            double fade=cfg.LoopMode=="Original" ? 0.02 : Math.Clamp(cfg.FadeSeconds,0.02,60);
            double? target=cfg.LoopMode=="Target" ? Math.Clamp(cfg.TargetSeconds,1,1800) : null;
            if(t.Game=="Red")
                return await MgbaBackend.Render(t,output,cfg,loops,fade,target,timeout.Token,preserveNative);
            double previous=0; bool? observedLoop=null;
            while(true)
            {
                long? actualLoops=await RunHost(t,raw,loops,fade,timeout.Token);
                observedLoop=actualLoops.HasValue?actualLoops.Value>0:null;
                // Non-looping sequence finished naturally; never stretch/truncate/fade it to a target.
                if(observedLoop==false){target=null;fade=0;break;}
                var wave=ReadWave(raw);
                if(!target.HasValue || wave.Seconds+0.001>=target.Value) break;
                if(wave.Seconds<=previous+0.01 || loops>=64)
                    throw new IOException("Sequence ended before the requested target duration");
                previous=wave.Seconds; loops=Math.Min(64,loops==0 ? 1 : loops*2+1); File.Delete(raw);
            }
            // CreateNew protects an output created by another process after the initial check.
            using var stream=new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.None,1<<20);
            created=true;
            return Normalize(raw,stream,target,fade,timeout.Token) with {IsLoop=observedLoop};
        }
        catch {if(created) {try {if(File.Exists(output)) File.Delete(output);} catch {}} throw;}
        finally {try {if(File.Exists(raw)) File.Delete(raw);} catch {}}
    }
}
