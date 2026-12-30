using System.Text;
using System.Text.Json;

namespace RedBlue;

// Read-only annotations. No title, status, or output settings are modified here.
static class WikiReference
{
    public static Dictionary<string,JsonElement> Load(string path)
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string,JsonElement>>(File.ReadAllText(path)) ?? new();
        }
        catch { return new(); }
    }
    public static string Format(Dictionary<string,JsonElement> data,string key,string language)
    {
        if(!data.TryGetValue(key,out var item))return UiText.Get(language,"wikiNoNotes");
        string Get(string k)=>item.TryGetProperty(k,out var v)?v.ToString():"";
        var s=new StringBuilder();
        void Add(string label,string value)
        {
            if(string.IsNullOrWhiteSpace(value))return;
            s.AppendLine(label).AppendLine(value.Replace("\n",Environment.NewLine)).AppendLine();
        }
        s.AppendLine(key).AppendLine();
        string T(string k)=>UiText.Get(language,k);
        if(Get("title").Length>0)Add(T("wikiScope"),Get("scope")+"  "+Get("title"));
        if(Get("candidate_ja").Length+Get("candidate_en").Length>0)
            Add(T("wikiCandidates"),Get("candidate_ja")+" / "+Get("candidate_en"));
        Add(T("wikiScene"),string.Join("\n",new[]{Get("scene"),Get("note")}.Where(x=>x.Length>0)));
        Add(T("wikiNames"),Get("wiki_names"));
        Add(T("wikiRelated"),Get("related_dx_scenes"));
        Add(T("wikiScripts")+" / "+Get("script_count"),Get("scripts"));
        Add(T("wikiAudio"),Get("related"));
        string match=Get("status");
        Add(T("wikiStatus"),match switch { "unknown"=>T("unmatched"), "confirmed" or "estimated"=>T(match), _=>match });
        Add(T("wikiOfficial"),Get("official"));
        Add(T("wikiSource"),Get("wiki"));
        Add(T("wikiSource"),Get("wiki_names_source"));
        return s.ToString();
    }
}
