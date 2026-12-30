using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;

namespace RedBlue;

public record WaveInfo(int Rate,int Channels,int Bits,long Data,long Frames,long LoopStart,long LoopEnd);
public record WaveStats(double Seconds,int Rate,int Bits,double Peak,double Rms,long Clipped);

public static class Audio
{
    static ushort U16(byte[] b,int p) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(p,2));
    static uint U32(byte[] b,int p) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(p,4));
    static byte[] Read(Stream s,int n) { var b=new byte[n]; s.ReadExactly(b); return b; }
    public static WaveInfo Probe(string path)
    {
        using var s=File.OpenRead(path);
        var h=Read(s,12);
        if(Encoding.ASCII.GetString(h,0,4)!="RIFF" || Encoding.ASCII.GetString(h,8,4)!="WAVE") throw new InvalidDataException("RIFF/WAVE required");
        int rate=0,ch=0,bits=0,align=0,kind=0; long data=-1,bytes=0,ls=-1,le=-1;
        while(s.Position+8<=s.Length)
        {
            var c=Read(s,8); string id=Encoding.ASCII.GetString(c,0,4); uint n=U32(c,4);
            long start=s.Position, next=start+n+(n&1);
            if(next>s.Length+1) throw new InvalidDataException("Truncated WAV");
            if(id=="fmt " && n>=16)
            {
                var f=Read(s,16); kind=U16(f,0); ch=U16(f,2); rate=checked((int)U32(f,4)); align=U16(f,12); bits=U16(f,14);
                if(kind==0xfffe && n>=40)
                {
                    var ext=Read(s,24);
                    if(new Guid(ext.AsSpan(8,16))==new Guid("00000001-0000-0010-8000-00aa00389b71"))kind=1;
                }
            }
            if(id=="data") {data=start; bytes=n;}
            if(id=="smpl" && n>=60)
            { var f=Read(s,60); if(U32(f,28)>0 && U32(f,40)==0) {ls=U32(f,44); le=(long)U32(f,48)+1;} }
            s.Position=next;
        }
        if(kind!=1 || ch<1 || ch>2 || rate<8000 || rate>192000 || bits is not (16 or 24 or 32) || align!=ch*bits/8 || data<0 || bytes%align!=0)
            throw new InvalidDataException("PCM 16/24/32-bit mono/stereo WAV required");
        long frames=bytes/align;
        if(ls<0 || le<=ls || le>frames) {ls=-1; le=-1;}
        return new(rate,ch,bits,data,frames,ls,le);
    }
    public static WaveStats Measure(string path)
    {
        var f=Probe(path);int width=f.Bits/8,align=width*f.Channels;
        using var s=File.OpenRead(path);s.Position=f.Data;
        var buf=new byte[4096*align];long left=f.Frames,clipped=0,count=0;double peak=0,sum=0,scale=Math.Pow(2,f.Bits-1);
        while(left>0)
        {
            int frames=(int)Math.Min(4096,left);s.ReadExactly(buf.AsSpan(0,frames*align));
            for(int p=0;p<frames*align;p+=width)
            {
                int v=width==2?(short)(buf[p]|buf[p+1]<<8):width==3?
                    ((buf[p]|buf[p+1]<<8|buf[p+2]<<16)<<8)>>8:BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan(p,4));
                double x=v/scale;peak=Math.Max(peak,Math.Abs(x));sum+=x*x;count++;
                if(Math.Abs(x)>=1.0-1.0/scale)clipped++;
            }
            left-=frames;
        }
        return new(f.Frames/(double)f.Rate,f.Rate,f.Bits,peak,Math.Sqrt(sum/Math.Max(1,count)),clipped);
    }
    static void WriteAscii(BinaryWriter w,string s) => w.Write(Encoding.ASCII.GetBytes(s));

    // Trim only the continuous outer silence of a verified non-looping prepared PCM.
    // A PCM16 frame is silent iff *all* channel sample magnitudes are <=32.
    // Equivalent threshold scales to native 24/32-bit PCM without requantization.
    public record EdgeTrim(long LeadingFrames,long TrailingFrames,long SourceFrames,int Rate);
    public static EdgeTrim TrimSilenceEdges(string input,string output,CancellationToken ct)
    {
        var f=Probe(input);int width=f.Bits/8,align=f.Channels*width;
        long threshold=32L << (f.Bits-16), min=f.Rate, keep=(f.Rate+1L)/2;
        const int batch=4096;
        using var src=File.OpenRead(input);
        byte[] buf=new byte[batch*align];
        bool IsSilent(int p)
        {
            for(int c=0;c<f.Channels;c++,p+=width)
            {
                long v=width==2?(short)(buf[p]|buf[p+1]<<8):
                    width==3?((buf[p]|buf[p+1]<<8|buf[p+2]<<16)<<8)>>8:
                    BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan(p,4));
                if(Math.Abs(v)>threshold)return false;
            }
            return true;
        }
        long first=0;
        while(first<f.Frames)
        {
            ct.ThrowIfCancellationRequested();
            int n=(int)Math.Min(batch,f.Frames-first);
            src.Position=f.Data+first*align;src.ReadExactly(buf.AsSpan(0,n*align));
            int i=0;while(i<n && IsSilent(i*align))i++;
            first+=i;if(i<n)break;
        }
        // Never shorten a wholly silent cue.
        if(first==f.Frames)return new(0,0,f.Frames,f.Rate);
        long last=f.Frames;
        while(last>first)
        {
            ct.ThrowIfCancellationRequested();
            int n=(int)Math.Min(batch,last-first);
            src.Position=f.Data+(last-n)*align;src.ReadExactly(buf.AsSpan(0,n*align));
            int i=n-1;while(i>=0 && IsSilent(i*align))i--;
            last-=n-1-i;if(i>=0)break;
        }
        long lead=first>=min?first-keep:0;
        long trail=f.Frames-last>=min?f.Frames-last-keep:0;
        if(lead==0&&trail==0)return new(0,0,f.Frames,f.Rate);
        long frames=f.Frames-lead-trail,bytes=checked(frames*align);
        if(bytes+(bytes&1)>uint.MaxValue-36)throw new InvalidDataException("Trimmed WAV exceeds RIFF limit");
        using var dst=new BinaryWriter(new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.None));
        WriteAscii(dst,"RIFF");dst.Write((uint)(36+bytes+(bytes&1)));WriteAscii(dst,"WAVEfmt ");
        dst.Write(16u);dst.Write((ushort)1);dst.Write((ushort)f.Channels);dst.Write(f.Rate);
        dst.Write(f.Rate*align);dst.Write((ushort)align);dst.Write((ushort)f.Bits);
        WriteAscii(dst,"data");dst.Write((uint)bytes);
        src.Position=f.Data+lead*align;
        for(long left=frames;left>0;)
        {
            ct.ThrowIfCancellationRequested();int n=(int)Math.Min(left,batch);
            src.ReadExactly(buf.AsSpan(0,n*align));dst.Write(buf,0,n*align);left-=n;
        }
        if((bytes&1)!=0)dst.Write((byte)0);
        return new(lead,trail,f.Frames,f.Rate);
    }

    public static void Expand(string input,string output,Settings cfg,string key,CancellationToken ct)
    {
        var f=Probe(input); int align=f.Channels*f.Bits/8;
        long ls=f.LoopStart, end=f.LoopEnd>0?f.LoopEnd:f.Frames;
        if(cfg.LoopStarts.TryGetValue(key,out double seconds))
        {
            if(!double.IsFinite(seconds) || seconds<0 || seconds*f.Rate>=f.Frames) throw new ArgumentException("Invalid loop start");
            ls=(long)(seconds*f.Rate); end=f.Frames;
        }
        bool loop=ls>=0 && ls<end && cfg.LoopMode!="Original";
        long limit=checked((long)f.Rate*1800); // maximum 30 minutes
        long wanted;
        if(!loop) wanted=f.Frames;
        else if(cfg.LoopMode=="Target") wanted=(long)Math.Round(Math.Clamp(cfg.TargetSeconds,0.1,1800)*f.Rate);
        else
        {
            int repeats=cfg.LoopMode=="Per track" && cfg.TrackRepeats.TryGetValue(key,out var r) ? r : cfg.Repeats;
            wanted=checked(end+(end-ls)*(Math.Clamp(repeats,1,32)-1));
        }
        if(wanted>limit || wanted*align>uint.MaxValue-128) throw new InvalidDataException("Output exceeds 30 minutes / RIFF limit");
        long fade=loop ? Math.Min(wanted,(long)(Math.Clamp(cfg.FadeSeconds,0,60)*f.Rate)) : 0;
        using var src=File.OpenRead(input);
        using var dst=new BinaryWriter(File.Create(output));
        WriteAscii(dst,"RIFF"); dst.Write((uint)(36+wanted*align)); WriteAscii(dst,"WAVEfmt ");
        dst.Write(16u); dst.Write((ushort)1); dst.Write((ushort)f.Channels); dst.Write(f.Rate);
        dst.Write(f.Rate*align); dst.Write((ushort)align); dst.Write((ushort)f.Bits);
        WriteAscii(dst,"data"); dst.Write((uint)(wanted*align));
        int batch=4096; var buf=new byte[batch*align]; long done=0;
        while(done<wanted)
        {
            long sourceFrame=done;
            if(loop && done>=end) sourceFrame=ls+(done-end)%(end-ls);
            long available=loop ? end-sourceFrame : f.Frames-sourceFrame;
            int take=(int)Math.Min(Math.Min(batch,wanted-done),available);
            if(take<=0) throw new InvalidDataException("Invalid loop range");
            src.Position=f.Data+sourceFrame*align; src.ReadExactly(buf.AsSpan(0,take*align));
            if(fade>0 && done+take>wanted-fade)
            {
                int width=f.Bits/8;
                for(int j=0;j<take;j++)
                {
                    long at=done+j; if(at<wanted-fade) continue;
                    double gain=(double)(wanted-1-at)/fade;
                    for(int c=0;c<f.Channels;c++)
                    {
                        int p=j*align+c*width;
                        int v=width==2 ? (short)(buf[p]|buf[p+1]<<8) :
                            width==3 ? ((buf[p]|buf[p+1]<<8|buf[p+2]<<16)<<8)>>8 :
                            BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan(p,4));
                        int x=(int)(v*gain);
                        for(int k=0;k<width;k++) buf[p+k]=(byte)(x>>(8*k));
                    }
                }
            }
            dst.Write(buf,0,take*align); done+=take; ct.ThrowIfCancellationRequested();
        }
    }
    public static async Task Run(string exe,IEnumerable<string> args,CancellationToken ct,string? workingDirectory=null)
    {
        var psi=new ProcessStartInfo(exe) {UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
        if(workingDirectory!=null) psi.WorkingDirectory=workingDirectory;
        foreach(var a in args) psi.ArgumentList.Add(a);
        using var p=Process.Start(psi) ?? throw new IOException("Process could not start");
        var stderr=p.StandardError.ReadToEndAsync(); var stdout=p.StandardOutput.ReadToEndAsync();
        using var reg=ct.Register(()=>{try {if(!p.HasExited) p.Kill(entireProcessTree:true);} catch {}});
        await p.WaitForExitAsync(ct); string err=await stderr; await stdout;
        if(p.ExitCode!=0) throw new IOException(Path.GetFileName(exe)+": "+err.Trim().Split('\n').LastOrDefault());
    }
    public static string? FindFfmpeg(Settings c)
    {
        var bundled=Path.Combine(AppContext.BaseDirectory,"tools","ffmpeg.exe");
        return File.Exists(bundled)?bundled:null;
    }
    public static string FindRedFfmpeg()
    {
        var specialized=Path.Combine(AppContext.BaseDirectory,"tools","ffmpeg.exe");
        if(!File.Exists(specialized) || !File.Exists(Path.Combine(AppContext.BaseDirectory,"tools","libsoxr.dll"))) throw new IOException("Red DC/SOXR preprocessing FFmpeg or libsoxr.dll missing");
        return specialized;
    }
    public static async Task Tag(string path,string title,Settings c,int number,CancellationToken ct,string? game=null)
    {
        var pythonDir=Path.Combine(AppContext.BaseDirectory,"backend","mgba","python");
        var exe=Path.Combine(pythonDir,"python.exe");
        var helper=Path.Combine(pythonDir,"rescue_tags.py");
        string releaseYear=(game??c.LastGame) switch {"Red" or "Blue"=>"2005","DX"=>"2020",_=>""};
        await Run(exe,["-B",helper,"write",Path.GetFullPath(path),title,c.Album,c.Artist,c.Genre,number.ToString(System.Globalization.CultureInfo.InvariantCulture),c.Cover,c.ComposerFor(game??c.LastGame),releaseYear],ct,pythonDir);
    }
    public static string SafeName(string s)
    {
        foreach(char c in Path.GetInvalidFileNameChars()) s=s.Replace(c,'_');
        s=s.Trim().TrimEnd('.'); if(s.Length>110) s=s[..110];
        if(s.Length==0) s="untitled";
        if(System.Text.RegularExpressions.Regex.IsMatch(s,@"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase)) s="_"+s;
        return s;
    }
    public static async Task<string> Export(Track t,Settings c,int number,CancellationToken ct,bool? allowEdgeTrim=null)
    {
        if(t.Game=="Red" && !MgbaBackend.Supports(t.Id))throw new IOException("Red ID excluded or unsupported");
        string key=t.Game+":"+t.Id;
        if(string.IsNullOrWhiteSpace(c.Output)) throw new IOException("Output folder is missing");
        Directory.CreateDirectory(c.Output);
        string ext=c.Format switch {"WAV"=>".wav","FLAC"=>".flac","MP3"=>".mp3","ALAC"=>".m4a",_=>throw new ArgumentException("Format")};
        string title=t.Title.Length>0?t.Title:t.Game+" "+t.Id;
        string dest=Path.Combine(c.Output,SafeName($"{number:D2} {t.Id} {title}")+ext);
        if(File.Exists(dest)) throw new IOException("Existing output protected: "+dest);
        string id=Guid.NewGuid().ToString("N"), temp=Path.Combine(c.Output,"."+id+".prepared.wav");
        string final=Path.Combine(c.Output,"."+id+ext);
        string generated=Path.Combine(c.Output,"."+id+".render.wav");
        string resampled=Path.Combine(c.Output,"."+id+".soxr.wav");
        string trimmed=Path.Combine(c.Output,"."+id+".edge.wav");
        EdgeTrim? edgeTrim=null;
        string reportTemp=Path.Combine(c.Output,"."+id+".quality.json"), reportDest=dest+".quality.json";
        RenderQuality? quality=null; bool reportMoved=false;
        try
        {
            if(!c.RenderedFiles.TryGetValue(key,out var input) || !File.Exists(input))
            {
                input=generated;
                var renderConfig=c;
                if(c.LoopStarts.ContainsKey(key))
                {
                    renderConfig=System.Text.Json.JsonSerializer.Deserialize<Settings>(System.Text.Json.JsonSerializer.Serialize(c))!;
                    renderConfig.LoopMode="Original";
                }
                quality=await Backend.Render(t,generated,renderConfig,ct,preserveNative:true);
            }
            if(input==generated && !c.LoopStarts.ContainsKey(key)) File.Move(generated,temp);
            else await Task.Run(()=>Expand(input,temp,c,key,ct),ct);
            // For DX the backend stages in Original mode; allowEdgeTrim carries the true user mode.
            bool verifiedNonLoop=(quality?.IsLoop ?? t.IsLoop)==false;
            if((allowEdgeTrim ?? c.LoopMode!="Original") && verifiedNonLoop && !c.LoopStarts.ContainsKey(key))
            {
                edgeTrim=await Task.Run(()=>TrimSilenceEdges(temp,trimmed,ct),ct);
                if(File.Exists(trimmed))File.Move(trimmed,temp,true);
            }
            if(c.Format=="WAV" && c.SampleRate==0 && c.Channels==0 && c.BitDepth==0) {File.Move(temp,final);}
            else
            {
                string ff=FindFfmpeg(c) ?? throw new IOException("FFmpeg required");
                string codec=c.Format switch {"FLAC"=>"flac","MP3"=>"libmp3lame","ALAC"=>"alac",
                    _=>c.BitDepth==24?"pcm_s24le":c.BitDepth==32?"pcm_s32le":"pcm_s16le"};
                string encodeInput=temp;
                if(t.Game=="Red" && c.SampleRate>0 && Probe(temp).Rate!=c.SampleRate)
                {
                    // Preserve SOXR on explicit Red rate changes, before shared encoding.
                    await Run(FindRedFfmpeg(),["-nostdin","-v","error","-n","-i",temp,
                        "-af","aresample="+c.SampleRate+":resampler=soxr:precision=28:osf=s32","-c:a","pcm_s32le",resampled],ct);
                    encodeInput=resampled;
                }
                var args=new List<string>{"-nostdin","-v","error","-n","-i",encodeInput,"-c:a",codec};
                if(c.SampleRate>0) args.AddRange(["-ar",c.SampleRate.ToString()]);
                else if(c.Format=="MP3")
                {
                    int rate=Probe(temp).Rate;
                    // MPEG-1 rates support the configured 320 kbps bitrate and common players.
                    if(rate is not (32000 or 44100 or 48000))
                        args.AddRange(["-ar",(rate<=44100?44100:48000).ToString()]);
                }
                if(c.Channels>0) args.AddRange(["-ac",c.Channels.ToString()]);
                if(c.Format=="MP3") args.AddRange(["-b:a",c.Mp3Bitrate+"k"]);
                if(c.Format=="FLAC") args.AddRange(["-compression_level",Math.Clamp(c.FlacLevel,0,8).ToString()]);
                if(c.Format is "FLAC" or "ALAC" && c.BitDepth>0)
                    args.AddRange(["-sample_fmt",c.BitDepth<=16?(c.Format=="ALAC"?"s16p":"s16"):(c.Format=="ALAC"?"s32p":"s32")]);
                args.AddRange(["-metadata","title="+title,"-metadata","album="+c.Album,"-metadata","artist="+c.Artist,
                    "-metadata","genre="+c.Genre,"-metadata","track="+number,final]);
                await Run(ff,args,ct);
            }
            await Tag(final,title,c,number,ct,t.Game);
            ct.ThrowIfCancellationRequested();
            if(quality!=null)
            {
                using(var stream=new FileStream(reportTemp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    System.Text.Json.JsonSerializer.Serialize(stream,new {t.Game,t.Id,Backend=t.Game=="Red"?"mGBA libretro, DC 5 Hz, SOXR":"VG Music Studio v0.2.2 headless",
                        HardwareComparison="unverified",Quality=quality,EdgeTrim=edgeTrim},new System.Text.Json.JsonSerializerOptions{WriteIndented=true});
                File.Move(reportTemp,reportDest,false); reportMoved=true;
            }
            try {File.Move(final,dest,false);} catch {if(reportMoved) File.Delete(reportDest);throw;}
            return dest;
        }
        finally { foreach(var p in new[]{temp,final,generated,resampled,trimmed,reportTemp}) {try {if(File.Exists(p)) File.Delete(p);} catch {}} }
    }
}
