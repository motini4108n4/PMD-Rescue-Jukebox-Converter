using System.Globalization;
using System.Text.Json;

namespace RedBlue;

public static class DxBackend
{
    public static async Task<string> Convert(Track t,Settings c,string destination,int number,CancellationToken ct)
    {
        MainForm.CheckDestination(c.DxInput,destination);
        Directory.CreateDirectory(destination);
        string stage=Path.Combine(destination,".pmd-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try
        {
            string key=t.Game+":"+t.Id;
            bool original=c.LoopMode=="Original" || t.LoopStart==null;
            if(t.LoopStart==null && c.LoopMode=="Target" && t.IsLoop!=false)
                throw new IOException("DX loop points are unknown or the track is non-looping; target duration is unavailable.");
            int passes=c.LoopMode=="Per track"?c.TrackRepeats.GetValueOrDefault(key,c.Repeats):c.Repeats;
            string lang=c.DxTitleLanguage=="ja-kana"?"ja":c.DxTitleLanguage;
            var args=new List<string>{"convert","--input",c.DxInput,"--output",stage,"--id",t.Id,
                "--format","WAV","--language",lang,"--mode",original?"original":"expand",
                "--passes",passes.ToString(CultureInfo.InvariantCulture),"--fade",(t.IsLoop==false?0:c.FadeSeconds).ToString(CultureInfo.InvariantCulture)};
            if(c.LoopMode=="Target" && t.IsLoop!=false)args.AddRange(["--minutes",(c.TargetSeconds/60).ToString(CultureInfo.InvariantCulture)]);
            string exe=Path.Combine(AppContext.BaseDirectory,"dx","RescueTeamDX_OST_CLI.exe");
            await Audio.Run(exe,args,ct);
            string wav=Directory.GetFiles(stage,"*.wav").Single();
            var prepared=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(c))!;
            prepared.Output=destination;prepared.LoopMode="Original";
            prepared.LoopStarts.Remove(key);prepared.RenderedFiles[key]=wav;
            return await Audio.Export(t,prepared,number,ct,allowEdgeTrim:c.LoopMode!="Original");
        }
        finally {try{Directory.Delete(stage,true);}catch{}}
    }
}
