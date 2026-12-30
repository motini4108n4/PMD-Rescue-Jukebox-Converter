using System.Text;
using System.Text.Json;

namespace RedBlue;

static class GateTests
{
    public static async Task Run(MainForm f,string dir,string red,string blue,string dx)
    {
        var checks=new List<object>();
        void Locked(string step)
        {
            var s=f.GateState;
            if(s.Loaded || s.Tracks!=0 || s.SettingsEnabled || !s.GameEnabled || s.Input.Length!=0)
                throw new Exception(step+" failed: "+s);
            checks.Add(new{step,locked=true});
        }
        void Open(string step,string game)
        {
            var s=f.GateState;
            if(!s.Loaded || s.Game!=game || s.Tracks==0 || !s.SettingsEnabled || !s.GameEnabled || s.Input.Length==0)
                throw new Exception(step+" failed: "+s);
            checks.Add(new{step,game,tracks=s.Tracks,unlocked=true});
        }
        Locked("startup");
        foreach(string language in Languages.Codes)
        {
            if(!f.UiLanguageEnabled)throw new Exception("UI language locked at startup");
            f.TestUiLanguage(language);
            if(f.CurrentUiLanguage!=language || f.SelectedUiLanguage!=language || Settings.Load().UiLanguage!=language || !f.UiLanguageEnabled)
                throw new Exception("UI language persistence failed: "+language);
            Locked("startup language "+language);
        }
        await f.SelectGame("Red",true,null,true);Locked("cancel red");
        string bad=Path.Combine(dir,"invalid.gba");File.WriteAllText(bad,"invalid");
        await f.SelectGame("Red",true,bad,true);Locked("invalid red");
        var loading=f.SelectGame("Red",true,red,true);
        if(!loading.IsCompleted)
        {
            var s=f.GateState;
            if(s.Loaded || s.Tracks!=0 || s.SettingsEnabled || s.GameEnabled)
                throw new Exception("Loading gate failed");
            checks.Add(new{step="loading",locked=true});
        }
        if(!await loading)throw new Exception("Red load failed");Open("red metadata","Red");
        if(f.VisibleTrackCount!=57)throw new Exception("Red default list count");
        string titleLanguage=f.CurrentTitleLanguage;
        f.TestUiLanguage("fr");
        if(f.CurrentTitleLanguage!=titleLanguage || f.VisibleTrackCount!=57)
            throw new Exception("UI/title language independence");
        if(Path.GetFileName(f.TestOutputPath())!="output")throw new Exception("Output folder");
        checks.Add(new{step="loaded language and output",independent=true});
        f.SetUnusedForTest(true);if(f.VisibleTrackCount!=59)throw new Exception("Red unused count");
        f.SetUnusedForTest(false);
        await f.SelectGame("Blue",true,null,true);Locked("cancel switch");
        if(!await f.SelectGame("Blue",true,blue,true))throw new Exception("Blue load failed");
        Open("blue metadata","Blue");
        if(f.VisibleTrackCount!=57)throw new Exception("Blue default list count");
        if(f.TestWorkerCount()!=Settings.Load().BlueWorkers)throw new Exception("Blue worker setting");
        checks.Add(new{step="blue worker setting",workers=f.TestWorkerCount()});
        f.SetUnusedForTest(true);if(f.VisibleTrackCount!=59)throw new Exception("Blue unused count");
        f.SetUnusedForTest(false);
        await f.SelectGame("DX",true,red,true);Locked("invalid DX folder");
        if(!await f.SelectGame("DX",true,dx,true))throw new Exception("DX load failed");
        Open("real DX metadata","DX");
        if(f.VisibleTrackCount!=87)throw new Exception("DX list count");
        await f.SelectGame("Red",true,blue,true);Locked("wrong game after DX");
        File.WriteAllText(Path.Combine(dir,"gate-results.json"),JsonSerializer.Serialize(
            new{passed=true,checks,manualDialogsVerified=false},new JsonSerializerOptions{WriteIndented=true}));
    }
}
