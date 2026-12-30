using System.Text.Json;

namespace RedBlue;

public record Track(string Game, string Id, string Source, string Format, string Evidence,
    string Status = "unmatched", string Title = "", string TitleLanguage = "", string TitleSource = "",
    long Offset = 0, long Size = 0, double? LoopStart = null,
    string ContainerPath = "", long ContainerOffset = 0, long ContainerSize = 0, int SequenceIndex = -1, int Player = -1, int TrackNo = 0, bool OptionalUnused = false, bool? IsLoop = null);

public record MatchInfo(string Title,string Status,string Evidence);

public class Settings
{
    public string UiLanguage { get; set; } = Languages.Detect();
    public string TitleLanguage { get; set; } = "ja";
    public string DxTitleLanguage { get; set; } = "ja";
    public bool ShowUnused { get; set; } = false;
    public string Input { get; set; } = "";
    public string RedInput { get; set; } = "";
    public string BlueInput { get; set; } = "";
    public string DxInput { get; set; } = "";
    public string LastGame { get; set; } = "Red";
    public string Output { get; set; } = "";
    public string Ffmpeg { get; set; } = "";
    public string TagCli { get; set; } = "";
    public string VgStudio { get; set; } = "";
    public string Mgba { get; set; } = "";
    public string Format { get; set; } = "WAV";
    public string Album { get; set; } = "";
    public string Artist { get; set; } = "";
    public string Genre { get; set; } = "Soundtrack";
    public string ComposerMode { get; set; } = "auto";
    public string ComposerCustom { get; set; } = "";
    public static string ComposerPreset(string game,bool japanese)
    {
        string names=japanese?"飯吉新,石綱淳泰":"Arata Iiyoshi,Atsuhiro Ishizuna";
        return game=="DX"?names+(japanese?",いとうけいすけ":",Keisuke Ito"):names;
    }
    public string ComposerFor(string game)=>ComposerMode switch {
        "none"=>"", "custom"=>ComposerCustom, "ja"=>ComposerPreset(game,true), "en"=>ComposerPreset(game,false),
        _=>ComposerPreset(game,UiLanguage=="ja")};
    public string Cover { get; set; } = "";
    public string LoopMode { get; set; } = "Common";
    public int Repeats { get; set; } = 2;
    public double TargetSeconds { get; set; } = 120;
    public double FadeSeconds { get; set; } = 5;
    public int Workers { get; set; } = 2;
    public int BlueWorkers { get; set; } = 6;
    public int SampleRate { get; set; } = 0;
    public int Channels { get; set; } = 0;
    public int BitDepth { get; set; } = 0;
    public int FlacLevel { get; set; } = 5;
    public int Mp3Bitrate { get; set; } = 320;
    public Dictionary<string, int> TrackRepeats { get; set; } = new();
    public Dictionary<string, double> LoopStarts { get; set; } = new();
    public Dictionary<string, string> RenderedFiles { get; set; } = new();
    public Dictionary<string, string> AlternateFiles { get; set; } = new();
    public Dictionary<string, string> Matches { get; set; } = new();
    // User title overrides are scoped to game, track ID and title language. The supplied catalogue is read-only.
    public Dictionary<string,string> TitleOverrides { get; set; } = new();
    public Dictionary<string, MatchInfo> MatchRecords { get; set; } = new();
    public Dictionary<string,string> Pairings { get; set; } = new();
    public static string FilePath => Environment.GetEnvironmentVariable("PMD_REDBLUE_SETTINGS") ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PMD Rescue Jukebox Converter", "settings.json");
    static Settings ReadSettings(string path)
    {
        string json=File.ReadAllText(path);
        var result=JsonSerializer.Deserialize<Settings>(json)??new();
        using var doc=JsonDocument.Parse(json);
        if(!doc.RootElement.TryGetProperty("DxTitleLanguage",out _))
            result.DxTitleLanguage=new[]{"ja","en","fr","de","it","es"}.Contains(result.TitleLanguage)?result.TitleLanguage:"ja";
        if(result.TitleLanguage is not ("ja" or "en"))result.TitleLanguage="ja";
        if(result.DxTitleLanguage is not ("ja" or "ja-kana" or "en" or "fr" or "de" or "it" or "es"))result.DxTitleLanguage="ja";
        result.UiLanguage=Languages.Normalize(result.UiLanguage);
        static void Migrate<T>(Dictionary<string,T> map)
        {
            foreach(string key in map.Keys.Where(k=>k.StartsWith("Blue:sound:",StringComparison.Ordinal)).ToArray())
            {
                string next="Blue:"+key[11..];
                if(!map.ContainsKey(next))map[next]=map[key];
                map.Remove(key);
            }
        }
        Migrate(result.TrackRepeats);Migrate(result.LoopStarts);Migrate(result.RenderedFiles);
        Migrate(result.AlternateFiles);Migrate(result.Matches);Migrate(result.MatchRecords);Migrate(result.Pairings);
        foreach(string key in result.Pairings.Keys.ToArray())
            if(result.Pairings[key].StartsWith("Blue:sound:",StringComparison.Ordinal))result.Pairings[key]="Blue:"+result.Pairings[key][11..];
        return result;
    }
    public static Settings Load()
    {
        try
        {
            if(File.Exists(FilePath))return ReadSettings(FilePath);
            if(Environment.GetEnvironmentVariable("PMD_REDBLUE_SETTINGS")==null)
            {
                string previous=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PMD Rescue Final Catalog UI","settings.json");
                if(File.Exists(previous))return ReadSettings(previous);
                previous=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PMD Rescue Red Quality Review UI","settings.json");
                if(File.Exists(previous))return ReadSettings(previous);
                previous=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PMD Rescue AllInOne UI","settings.json");
                if(File.Exists(previous))return ReadSettings(previous);
                string unified=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PMD Rescue Unified UI","settings.json");
                if(File.Exists(unified))return ReadSettings(unified);
                string old=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PMD Red Blue OST Tool VG","settings.json");
                if(File.Exists(old))return ReadSettings(old);
            }
        }
        catch{}
        return new();
    }
    public void Save() { Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!); var tmp=FilePath+".tmp"; File.WriteAllText(tmp,JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true})); File.Move(tmp,FilePath,true); }
}

public static class Languages
{
    public static readonly string[] Codes = ["ja", "en", "ko", "zh-CN", "zh-TW", "fr", "de", "it", "es"];
    public static string Detect() => Normalize(System.Globalization.CultureInfo.CurrentUICulture.Name);
    public static string Normalize(string? name)
    {
        var s=(name??"").ToLowerInvariant();
        if(s.StartsWith("ja")) return "ja";
        if(s.StartsWith("en")) return "en";
        if(s.StartsWith("ko")) return "ko";
        foreach(string c in new[]{"fr","de","it","es"})if(s.StartsWith(c))return c;
        if(s.StartsWith("zh")) return s.Contains("hant")||s.Contains("-tw")||s.Contains("-hk")||s.Contains("-mo") ? "zh-TW" : "zh-CN";
        return "ja";
    }
}
