using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RedBlue;

static class FinalValidation
{
    static void Require(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
    public static List<Track> Scan(string game,string path)
    {
        if(game!="DX")return FinalCatalog.Apply(game,Inspect.Scan(path).Where(t=>t.Game==game &&
            (game=="Red"?t.Player==0 && MgbaBackend.Supports(t.Id):t.Format=="SDAT/SSEQ")));
        var si=new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"dx","RescueTeamDX_OST_CLI.exe"))
            {UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8};
        foreach(var a in new[]{"scan","--input",path})si.ArgumentList.Add(a);
        using var p=Process.Start(si)!;var o=p.StandardOutput.ReadToEndAsync();var e=p.StandardError.ReadToEndAsync();
        p.WaitForExit();string json=o.GetAwaiter().GetResult();string err=e.GetAwaiter().GetResult();
        if(p.ExitCode!=0)throw new IOException(err);
        var clips=JsonNode.Parse(json)!["clips"]!.AsArray();
        return FinalCatalog.Apply(game,clips.Where(n=>n!=null).Select(n=>new Track("DX",n!["id"]!.ToString(),n["path"]!.ToString(),"Unity/AudioClip",
            "Loop: "+n["loop_state"],LoopStart:n["loop_start"]?.GetValue<long?>() is long ls && n["rate"]!.GetValue<int>()>0 ? ls/(double)n["rate"]!.GetValue<int>() : null, IsLoop:n["loop_state"]?.ToString() switch {"loop"=>true,"once"=>false,_=>(bool?)null})));
    }
    static void SyntheticWave(string path)
    {
        const int rate=22050,frames=rate;using var w=new BinaryWriter(File.Create(path),Encoding.ASCII);
        void S(string s)=>w.Write(Encoding.ASCII.GetBytes(s));
        S("RIFF");w.Write(36+frames*2+68);S("WAVEfmt ");w.Write(16);w.Write((ushort)1);w.Write((ushort)1);
        w.Write(rate);w.Write(rate*2);w.Write((ushort)2);w.Write((ushort)16);S("data");w.Write(frames*2);
        var random=new Random(123);for(int i=0;i<frames;i++)w.Write((short)random.Next(-4000,4001));
        S("smpl");w.Write(60);var smpl=new byte[60];
        BitConverter.GetBytes(1).CopyTo(smpl,28);BitConverter.GetBytes(rate/4).CopyTo(smpl,44);
        BitConverter.GetBytes(rate*3/4-1).CopyTo(smpl,48);w.Write(smpl);
    }
    public static async Task Run(string dir,string red,string blue,string dx)
    {
        Directory.CreateDirectory(dir);var report=new List<object>();
        void Stage(string s)=>File.AppendAllText(Path.Combine(dir,"progress.txt"),s+Environment.NewLine);
        MgbaBackend.ValidateRom(red);
        var all=new Dictionary<string,List<Track>>();
        foreach(var (g,path,n,defaults) in new[]{("Red",red,59,57),("Blue",blue,59,57),("DX",dx,87,87)})
        {
            Stage("scan "+g);var list=Scan(g,path);all[g]=list;
            Require(list.Count==n && list.Count(t=>!t.OptionalUnused)==defaults,g+" count");
            Require(list.Select(t=>t.Id).Distinct().Count()==n,g+" duplicate IDs");
            Require(list.Select(t=>t.TrackNo).SequenceEqual(Enumerable.Range(1,n)),g+" order");
            var langs=g=="DX"?new[]{"ja","ja-kana","en","fr","it","de","es"}:new[]{"ja","en"};
            foreach(var t in list)foreach(string lang in langs)
            {
                var d=FinalCatalog.Display(t,lang);
                Require(d.Title.Length>0 && d.TitleLanguage==lang && d.TrackNo==t.TrackNo,g+" title "+t.Id+" "+lang);
                if(lang!="ja")Require(d.Status==(lang=="ja-kana"?"transcribed":"estimated"),g+" translation status");
            }
            report.Add(new{game=g,total=n,defaultCount=defaults,languages=langs,first=list[0].Id,last=list[^1].Id});
        }
        Require(all["Red"].Select(t=>t.Id).SequenceEqual(all["Blue"].Select(t=>t.Id)),"Red/Blue order mismatch");
        var common=FinalCatalog.Entries.Where(e=>e.Game=="Red"&&!e.OptionalUnused).OrderBy(e=>e.TrackNo).Select(e=>e.Id).ToArray();
        var shared=FinalCatalog.Entries.Where(e=>e.Game=="DX" && e.ReferenceBlueId!=null && common.Contains(e.ReferenceBlueId))
            .OrderBy(e=>e.TrackNo).Select(e=>e.ReferenceBlueId!).Distinct().ToArray();
        Require(common.Length==57 && common.SequenceEqual(shared),"DX common order mismatch");
        var excluded=new[]{"0026","0027","0028","0029","0030","0031","0034","0035","0037","0038","0117","0118","0119","0122","0127"};
        Require(excluded.All(id=>!all["Red"].Any(t=>t.Id==id) && !MgbaBackend.Supports(id)),"Red excluded IDs");
        foreach(string code in Languages.Codes)
        {
            Require(Languages.Normalize(code)==code,"UI language normalization");
            foreach(string k in new[]{"selectGame","lang","unused","start","confirmed","estimated"})Require(UiText.Get(code,k).Length>0,"UI text");
        }
        Stage("synthetic export");string input=Path.Combine(dir,"合成入力.wav");SyntheticWave(input);
        var expanded=Path.Combine(dir,"loop-test.wav");Audio.Expand(input,expanded,new Settings{LoopMode="Common",Repeats=2,FadeSeconds=0},"test",CancellationToken.None);
        var probe=Audio.Probe(expanded);Require(Math.Abs(probe.Frames/(double)probe.Rate-1.25)<0.0001,"loop duration");
        var per=new Settings{LoopMode="Per track",Repeats=1,FadeSeconds=0};per.TrackRepeats["test"]=3;
        string perFile=Path.Combine(dir,"per-track.wav");Audio.Expand(input,perFile,per,"test",CancellationToken.None);
        var perProbe=Audio.Probe(perFile);Require(Math.Abs(perProbe.Frames/(double)perProbe.Rate-1.75)<0.0002,"per-track loop");
        string targetFile=Path.Combine(dir,"target.wav");Audio.Expand(input,targetFile,new Settings{LoopMode="Target",TargetSeconds=2,FadeSeconds=0},"test",CancellationToken.None);
        var targetProbe=Audio.Probe(targetFile);Require(targetProbe.Frames==targetProbe.Rate*2,"target loop");
        var formatResults=new List<object>();
        foreach(string fmt in new[]{"WAV","FLAC","MP3","ALAC"})
        {
            var t=FinalCatalog.Display(all["DX"][0],"ja-kana");string key=t.Game+":"+t.Id;
            var c=new Settings{Output=Path.Combine(dir,fmt),Format=fmt,LoopMode="Original",Album="試験アルバム",Artist="試験",Genre="Test"};
            c.RenderedFiles[key]=input;
            string output=await Audio.Export(t,c,t.TrackNo,CancellationToken.None);
            Require(Path.GetFileName(output).StartsWith("01 "+t.Id+" ",StringComparison.Ordinal),"file naming");
            string py=Path.Combine(AppContext.BaseDirectory,"backend","mgba","python","python.exe");
            string helper=Path.Combine(AppContext.BaseDirectory,"backend","mgba","python","rescue_tags.py");
            await Audio.Run(py,["-B",helper,"verify",output,t.Title,c.Album,c.Artist,c.Genre,t.TrackNo.ToString(),""],CancellationToken.None);
            string hash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(output)));bool protectedFile=false;
            try{await Audio.Export(t,c,t.TrackNo,CancellationToken.None);}catch(IOException){protectedFile=true;}
            Require(protectedFile && hash==Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(output))),"existing output protection");
            formatResults.Add(new{format=fmt,tagsVerified=true,overwriteProtected=true,filename=Path.GetFileName(output)});
        }
        var composerCases=new List<object>();
        foreach (string game in new[]{"Red","Blue","DX"})
        foreach (string mode in new[]{"ja","en","auto","custom","none"})
        foreach (string fmt in new[]{"WAV","FLAC","MP3","ALAC"})
        {
            var t=FinalCatalog.Display(all[game][0],"ja");
            string expected=mode switch {
                "none"=>"", "custom"=>"Independent,Custom", "en"=>"Arata Iiyoshi,Atsuhiro Ishizuna"+(game=="DX"?",Keisuke Ito":""),
                _=>"飯吉新,石綱淳泰"+(game=="DX"?",いとうけいすけ":"")};
            string path=Path.Combine(dir,"composer",game,mode,fmt);
            var c=new Settings{UiLanguage="ja",Output=path,Format=fmt,LoopMode="Original",Album="既存アルバム",Artist="既存アーティスト",Genre="Soundtrack",ComposerMode=mode,ComposerCustom="Independent,Custom"};
            c.RenderedFiles[t.Game+":"+t.Id]=input;
            string file=await Audio.Export(t,c,t.TrackNo,CancellationToken.None);
            string py=Path.Combine(AppContext.BaseDirectory,"backend","mgba","python","python.exe");
            string helper=Path.Combine(AppContext.BaseDirectory,"backend","mgba","python","rescue_tags.py");
            Require(c.ComposerFor(game)==expected,"composer preset "+game+" "+mode);
            string year=game=="DX"?"2020":"2005";
            await Audio.Run(py,["-B",helper,"verify",file,t.Title,c.Album,c.Artist,c.Genre,t.TrackNo.ToString(),"",expected,year],CancellationToken.None);
            composerCases.Add(new{game,mode,format=fmt,expected,year,passed=true});
        }
        File.WriteAllText(Path.Combine(dir,"composer-cases.json"),JsonSerializer.Serialize(composerCases,new JsonSerializerOptions{WriteIndented=true}));
        var languageResults=new List<object>();
        foreach(string lang in new[]{"ja","ja-kana","en","fr","it","de","es"})
        {
            var t=FinalCatalog.Display(all["DX"][0],lang);
            var c=new Settings{UiLanguage="ko",DxTitleLanguage=lang,Output=Path.Combine(dir,"languages",lang),Format="FLAC",
                LoopMode="Original",Album="試験アルバム",Artist="試験",Genre="Test"};
            c.RenderedFiles[t.Game+":"+t.Id]=input;
            string file=await Audio.Export(t,c,t.TrackNo,CancellationToken.None);
            Require(Path.GetFileName(file).Contains(Audio.SafeName($"{t.TrackNo:D2} {t.Id} {t.Title}")),"language filename");
            string py=Path.Combine(AppContext.BaseDirectory,"backend","mgba","python","python.exe");
            string helper=Path.Combine(AppContext.BaseDirectory,"backend","mgba","python","rescue_tags.py");
            await Audio.Run(py,["-B",helper,"verify",file,t.Title,c.Album,c.Artist,c.Genre,t.TrackNo.ToString(),""],CancellationToken.None);
            languageResults.Add(new{language=lang,uiLanguage=c.UiLanguage,filenameAndTags=true});
        }
        Stage("parallel and cancellation");
        var pc=new Settings{Output=Path.Combine(dir,"parallel"),Format="FLAC",LoopMode="Original"};
        var ts=all["Blue"].Take(2).Select(t=>FinalCatalog.Display(t,"ja")).ToArray();
        foreach(var t in ts)pc.RenderedFiles[t.Game+":"+t.Id]=input;
        var outputs=await Task.WhenAll(ts.Select(t=>Audio.Export(t,pc,t.TrackNo,CancellationToken.None)));
        Require(outputs.Distinct().Count()==2,"parallel outputs");
        using var canceled=new CancellationTokenSource();canceled.Cancel();bool stopped=false;
        try{await Audio.Export(ts[0],pc,99,canceled.Token);}catch(OperationCanceledException){stopped=true;}
        Require(stopped && !Directory.EnumerateFiles(pc.Output).Any(f=>Path.GetFileName(f).StartsWith("99 ")),"cancellation cleanup");
        using(var running=new CancellationTokenSource(TimeSpan.FromMilliseconds(300)))
        {
            bool killed=false;
            try{await Audio.Run(Path.Combine(AppContext.BaseDirectory,"backend","mgba","python","python.exe"),
                ["-B","-c","import time; time.sleep(30)"],running.Token);}
            catch(OperationCanceledException){killed=true;}
            Require(killed,"running process cancellation");
        }
        bool blocked=false;try{MainForm.CheckDestination(dx,Path.Combine(dx,"invalid-output"));}catch(IOException){blocked=true;}
        Require(blocked,"input/output protection");
        string settings=Path.Combine(dir,"settings-test.json");string? previous=Environment.GetEnvironmentVariable("PMD_REDBLUE_SETTINGS");
        try
        {
            Environment.SetEnvironmentVariable("PMD_REDBLUE_SETTINGS",settings);
            File.WriteAllText(settings,"{\"UiLanguage\":\"fr\",\"TitleLanguage\":\"en\",\"TrackRepeats\":{\"Blue:sound:0040\":3}}");
            var c=Settings.Load();Require(c.Genre=="Soundtrack" && c.ComposerMode=="auto","metadata defaults");Require(c.UiLanguage=="fr" && c.TitleLanguage=="en" && c.DxTitleLanguage=="en" && c.TrackRepeats["Blue:0040"]==3,"settings migration");
            c.DxTitleLanguage="ja-kana";c.Genre="Custom genre";c.Artist="Existing Artist";c.Album="Existing Album";c.ComposerMode="custom";c.ComposerCustom="Independent,Custom";c.Save();
            var saved=Settings.Load();Require(saved.DxTitleLanguage=="ja-kana" && saved.Genre=="Custom genre" && saved.Artist=="Existing Artist" && saved.Album=="Existing Album" && saved.ComposerMode=="custom" && saved.ComposerCustom=="Independent,Custom","settings persistence");
        }
        finally{Environment.SetEnvironmentVariable("PMD_REDBLUE_SETTINGS",previous);}
        File.WriteAllText(Path.Combine(dir,"report.json"),JsonSerializer.Serialize(new{passed=true,catalog=report,formats=formatResults,dxLanguages=languageResults,
            loopSeconds=probe.Frames/(double)probe.Rate,parallel=true,cancellation=true,inputProtection=true,settings=true,manualGuiVerified=false},new JsonSerializerOptions{WriteIndented=true}));
    }
    public static async Task<string> Export(string dir,string game,string input,string id,string lang,string format,int passes)
    {
        Directory.CreateDirectory(dir);if(game=="Red")MgbaBackend.ValidateRom(input);
        var raw=Scan(game,input).Single(t=>t.Id==id);var t=FinalCatalog.Display(raw,lang);
        var c=new Settings{Output=dir,Format=format,LoopMode="Common",Repeats=passes,FadeSeconds=5,
            DxInput=game=="DX"?input:"",DxTitleLanguage=lang,Album="検証",Artist="検証",Genre="Video Game"};
        return game=="DX"?await DxBackend.Convert(t,c,dir,t.TrackNo,CancellationToken.None):await Audio.Export(t,c,t.TrackNo,CancellationToken.None);
    }
}
