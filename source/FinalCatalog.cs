using System.Text.Json;
using System.Text.Json.Serialization;

namespace RedBlue;

public sealed class FinalEntry
{
    public string Game { get; set; }="";
    public string Id { get; set; }="";
    [JsonPropertyName("source_id")] public string SourceId { get; set; }="";
    [JsonPropertyName("track_no")] public int TrackNo { get; set; }
    public Dictionary<string,string> Titles { get; set; }=new();
    [JsonPropertyName("optional_unused")] public bool OptionalUnused { get; set; }
    [JsonPropertyName("original_ja")] public string OriginalJa { get; set; }="";
    [JsonPropertyName("reference_blue_id")] public string? ReferenceBlueId { get; set; }
    public Dictionary<string,string> Authority { get; set; }=new();
}

public static class FinalCatalog
{
    static readonly Lazy<List<FinalEntry>> EntriesLazy=new(()=>
    {
        var path=Path.Combine(AppContext.BaseDirectory,"data","final_catalog.json");
        return JsonSerializer.Deserialize<List<FinalEntry>>(File.ReadAllText(path),
            new JsonSerializerOptions{PropertyNameCaseInsensitive=true}) ?? throw new InvalidDataException("Empty final catalog");
    });
    public static IReadOnlyList<FinalEntry> Entries=>EntriesLazy.Value;
    static readonly Lazy<Dictionary<string,FinalEntry>> IndexLazy=new(()=>Entries.ToDictionary(e=>e.Game+":"+e.Id,StringComparer.Ordinal));
    public static List<Track> Apply(string game,IEnumerable<Track> scanned)
    {
        var byId=new Dictionary<string,Track>(StringComparer.Ordinal);
        foreach(var t in scanned.Where(t=>t.Game==game))
        {
            string id=game=="Blue" && t.SequenceIndex>=0 ? t.SequenceIndex.ToString("D4") : t.Id;
            if(!IndexLazy.Value.ContainsKey(game+":"+id))continue;
            if(!byId.TryAdd(id,t))throw new InvalidDataException("Ambiguous input ID: "+game+":"+id);
        }
        var expected=Entries.Where(e=>e.Game==game).OrderBy(e=>e.TrackNo).ToList();
        if(expected.Count==0)throw new InvalidDataException("Unknown game: "+game);
        var missing=expected.Where(e=>!byId.ContainsKey(e.Id)).Select(e=>e.Id).ToArray();
        if(missing.Length>0)throw new InvalidDataException("Missing catalog IDs: "+string.Join(", ",missing));
        return expected.Select(e=>byId[e.Id] with {Id=e.Id,TrackNo=e.TrackNo,OptionalUnused=e.OptionalUnused}).ToList();
    }
    public static Track Display(Track t,string language)
    {
        if(!IndexLazy.Value.TryGetValue(t.Game+":"+t.Id,out var e))return t;
        if(!e.Titles.TryGetValue(language,out var title))language="ja";
        title=e.Titles[language];
        string authority=e.Authority.GetValueOrDefault(language,"unverified");
        string status=authority.StartsWith("user_confirmed",StringComparison.Ordinal)?"confirmed":
            authority=="kana_transcription"?"transcribed":"estimated";
        return t with {Title=title,TitleLanguage=language,Status=status,
            TitleSource=$"Final catalog · {e.SourceId} · {authority}",TrackNo=e.TrackNo,OptionalUnused=e.OptionalUnused};
    }
}
