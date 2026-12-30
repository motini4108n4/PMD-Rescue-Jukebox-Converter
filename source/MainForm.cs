using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RedBlue;

public class MainForm : Form
{
    Settings cfg=Settings.Load();
    readonly List<Track> tracks=[];
    readonly Dictionary<string,JsonNode> rescue=new();
    JsonNode dxCatalog=new JsonObject();
    readonly Dictionary<string,JsonElement> wiki;
    readonly bool demo;
    protected override bool ShowWithoutActivation=>demo;
    protected override CreateParams CreateParams
    {
        get
        {
            var p=base.CreateParams;
            if(demo)p.ExStyle|=0x08000000|0x00000080; // NOACTIVATE | TOOLWINDOW
            return p;
        }
    }
    string game="";
    bool loaded;
    CancellationTokenSource? active;
    readonly List<string> tempPreviews=[];
    readonly List<string> previewDirs=[];
    TableLayoutPanel root=null!;
    ListView list=null!;
    TextBox input=null!,output=null!,log=null!;
    ComboBox cover=null!,ui=null!,titleLang=null!,gameBox=null!,format=null!,mode=null!,artist=null!,album=null!,genre=null!,composer=null!,
        rate=null!,channels=null!,bits=null!;
    NumericUpDown repeat=null!,minutes=null!,fade=null!,workers=null!,flac=null!,mp3=null!;
    ProgressBar progress=null!;
    Label status=null!,count=null!;
    Button start=null!,stop=null!;
    readonly TextBox[] custom=new TextBox[3];
    static readonly string[] Games=["Red","Blue","DX"];
    static readonly string[] Modes=["original","common","pertrack","targetmode"];
    static readonly string[] LanguageNames=["日本語","English","한국어","简体中文","繁體中文","Français","Deutsch","Italiano","Español"];
    string ActiveTitleLanguage => game=="DX"?cfg.DxTitleLanguage:cfg.TitleLanguage;
    string[] ActiveTitleCodes => game=="DX"?["ja","ja-kana","en","fr","it","de","es"]:["ja","en"];
    string[] ActiveTitleNames => game=="DX"?["日本語（漢字）","日本語（かな）","English","Français","Italiano","Deutsch","Español"]:["日本語","English"];
    void SetTitleLanguage(string value){if(game=="DX")cfg.DxTitleLanguage=value;else cfg.TitleLanguage=value;}
    static readonly string[] Formats=["WAV","FLAC","MP3","ALAC"];
    static string AlbumPreset(string g)=>g switch {
        "Red"=>"ポケモン不思議のダンジョン 赤の救助隊",
        "Blue"=>"ポケモン不思議のダンジョン 青の救助隊",_=>"ポケモン不思議のダンジョン 救助隊DX"};
    [DllImport("winmm.dll",CharSet=CharSet.Unicode)] static extern bool PlaySound(string? path,IntPtr h,uint flags);
    string T(string k)=>UiText.Get(cfg.UiLanguage,k);
    string Key(Track t)=>t.Game+":"+t.Id;
    string Resource(string p)=>Path.Combine(AppContext.BaseDirectory,p);
    string DxExe=>Resource(@"dx\RescueTeamDX_OST_CLI.exe");
    public MainForm(bool demo=false)
    {
        this.demo=demo;
        if(demo){cfg.UiLanguage="ja";cfg.TitleLanguage="ja";}
        if(string.IsNullOrWhiteSpace(cfg.Output))cfg.Output=AppContext.BaseDirectory;
        if(string.IsNullOrEmpty(cfg.Album))cfg.Album=AlbumPreset("Red");
        if(string.IsNullOrEmpty(cfg.Artist))cfg.Artist="Spike Chunsoft";
        Text="PMD Rescue Jukebox Converter v1.1.1"; Width=1180;Height=1000;MinimumSize=new Size(980,820);BackColor=Color.WhiteSmoke;
        wiki=WikiReference.Load(Resource(@"data\wiki_annotations.json"));
        StartPosition=FormStartPosition.CenterScreen; Font=new Font("Segoe UI",10);
        try
        {
            var a=JsonNode.Parse(File.ReadAllText(Resource(@"data\rescue_catalog.json")))!["tracks"]!.AsArray();
            foreach(var n in a) if(n!=null) rescue[n["game"]!.ToString()+":"+n["id"]!.ToString()]=n;
            dxCatalog=JsonNode.Parse(File.ReadAllText(Resource(@"data\catalog.json")))!;
        } catch(Exception) {}
        Build();
        FormClosing+=(_,e)=>{
            if(active!=null){e.Cancel=true;active.Cancel();status.Text=T("stop");return;}
            if(!demo)try{ReadFields();cfg.Save();}catch{}
        };
        FormClosed+=(_,_)=>{PlaySound(null,IntPtr.Zero,0);foreach(var p in tempPreviews)try{File.Delete(p);}catch{}
            foreach(var p in previewDirs)try{Directory.Delete(p,false);}catch{}};
    }
    string InputPath()=>game switch {"Red"=>cfg.RedInput,"Blue"=>cfg.BlueInput,"DX"=>cfg.DxInput,_=>""};
    void SetInput(string p){if(game=="Red")cfg.RedInput=p;else if(game=="Blue")cfg.BlueInput=p;else cfg.DxInput=p;}
    static TableLayoutPanel Grid(int cols=1)
    {
        var g=new TableLayoutPanel {ColumnCount=cols,Dock=DockStyle.Fill,AutoSize=false,Margin=new Padding(0)};
        for(int i=0;i<cols;i++)g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/cols));return g;
    }
    static Label Label(string s)=>new(){Text=s,AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(4,3,4,3)};
    static ComboBox Combo(IEnumerable<string> values,string value,bool editable=false)
    {
        var c=new ComboBox {Dock=DockStyle.Fill,DropDownStyle=editable?ComboBoxStyle.DropDown:ComboBoxStyle.DropDownList};
        c.Items.AddRange(values.Cast<object>().ToArray());
        int index=c.Items.IndexOf(value);
        if(index>=0)c.SelectedIndex=index;
        else if(editable)c.Text=value;
        else if(c.Items.Count>0)c.SelectedIndex=0;
        return c;
    }
    static TextBox Entry(string s)=>new(){Text=s,Dock=DockStyle.Fill};
    static NumericUpDown Num(decimal value,decimal min,decimal max,int decimals=0)=>
        new(){Minimum=min,Maximum=max,DecimalPlaces=decimals,Value=Math.Clamp(value,min,max),Dock=DockStyle.Fill};
    static void Cell(TableLayoutPanel g,int col,int row,string label,Control c)
    {
        g.Controls.Add(Label(label),col,row*2);c.Dock=DockStyle.Fill;g.Controls.Add(c,col,row*2+1);
    }
    static void Span(TableLayoutPanel g,Control c,int col,int row,int span)
    {g.Controls.Add(c,col,row);g.SetColumnSpan(c,span);}
    static void AddRow(TableLayoutPanel g,int height=0)
    {g.RowStyles.Add(height==0?new RowStyle(SizeType.AutoSize):new RowStyle(SizeType.Absolute,height));}
    GroupBox Group(string key,Control body)
    {
        var g=new GroupBox {Text=T(key),Dock=DockStyle.Fill,Padding=new Padding(8,8,8,8),Margin=new Padding(0,3,0,3)};
        g.Controls.Add(body);return g;
    }
    Button Btn(string k,Action action)
    {
        var b=new Button {Text=T(k),AutoSize=true,Padding=new Padding(5,2,5,2),Margin=new Padding(3)};
        b.Click+=(_,_)=>{try{action();}catch(Exception e){MessageBox.Show(this,e.Message,T("error"));}};return b;
    }
    void Build()
    {
        SuspendLayout();
        foreach(Control old in Controls.Cast<Control>().ToArray()){Controls.Remove(old);old.Dispose();}
        root=Grid();root.Padding=new Padding(14,10,14,10);Controls.Add(root);
        foreach(int h in new[]{76,112,204,0,155,38,105}) 
            if(h==0)root.RowStyles.Add(new RowStyle(SizeType.Percent,100));else AddRow(root,h);
        var header=Grid();AddRow(header,36);
        header.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        header.Controls.Add(new Label {Text="PMD Rescue Jukebox Converter v1.1.1",Font=new Font("Segoe UI",17,FontStyle.Bold),AutoSize=true,Margin=new Padding(0,0,18,0)},0,0);
        var head=new FlowLayoutPanel {Dock=DockStyle.Fill,WrapContents=false,Padding=new Padding(0,2,0,0),AutoScroll=true};
        header.Controls.Add(head,0,1);
        head.Controls.Add(Label(T("selectGame")));
        string[] gameLabels=[T("redgame"),T("bluegame"),T("dxgame")];
        gameBox=Combo(new[]{T("selectGame")}.Concat(gameLabels),game.Length==0?T("selectGame"):gameLabels[Array.IndexOf(Games,game)]);
        gameBox.Width=160;head.Controls.Add(gameBox);
        gameBox.SelectionChangeCommitted+=async (_,_)=>{
            if(gameBox.SelectedIndex>0)await SelectGame(Games[gameBox.SelectedIndex-1]);
        };
        head.Controls.Add(Label(T("ui")));ui=Combo(LanguageNames,LanguageNames[Array.IndexOf(Languages.Codes,cfg.UiLanguage) >=0?Array.IndexOf(Languages.Codes,cfg.UiLanguage):0]);ui.Width=120;head.Controls.Add(ui);
        head.Controls.Add(Label(T("lang")));titleLang=Combo(ActiveTitleNames,ActiveTitleNames[Math.Max(0,Array.IndexOf(ActiveTitleCodes,ActiveTitleLanguage))]);titleLang.Width=165;head.Controls.Add(titleLang);
        ui.SelectionChangeCommitted+=(_,_)=>SetUiLanguage(Languages.Codes[ui.SelectedIndex]);
        titleLang.SelectionChangeCommitted+=(_,_)=>{ReadFields();SetTitleLanguage(ActiveTitleCodes[titleLang.SelectedIndex]);cfg.Save();RefreshList();};
        root.Controls.Add(header,0,0);
        var src=Grid(5);src.ColumnStyles.Clear();
        foreach(float w in new[]{12f,49f,13f,13f,13f})src.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,w));
        input=Entry(loaded?InputPath():"");input.ReadOnly=true;output=Entry(loaded?cfg.Output:"");
        src.Controls.Add(Label(T("input")),0,0);src.Controls.Add(input,1,0);src.SetColumnSpan(input,2);
        src.Controls.Add(Btn("browse",BrowseInput),3,0);
        if(game=="Blue")src.Controls.Add(Btn("folderpick",BrowseFolder),4,0);
        src.Controls.Add(Label(T("out")),0,1);src.Controls.Add(output,1,1);src.SetColumnSpan(output,2);
        src.Controls.Add(Btn("browse",()=>{using var d=new FolderBrowserDialog();if(d.ShowDialog(this)==DialogResult.OK)output.Text=d.SelectedPath;}),3,1);
        root.Controls.Add(Group("sourcepanel",src),0,1);
        var meta=Grid(3);
        foreach(int height in new[]{24,32,24,32,24,32})AddRow(meta,height);
        artist=Combo(["Spike Chunsoft","スパイク・チュンソフト",T("custom")],loaded?cfg.Artist:"",true);
        album=Combo(["ポケモン不思議のダンジョン 赤の救助隊","ポケモン不思議のダンジョン 青の救助隊","ポケモン不思議のダンジョン 救助隊DX",
            "Pokémon Mystery Dungeon: Red Rescue Team","Pokémon Mystery Dungeon: Blue Rescue Team","Pokémon Mystery Dungeon: Rescue Team DX",T("custom")],loaded?cfg.Album:"",true);
        genre=Combo(["Soundtrack","Video Game",T("custom")],loaded?cfg.Genre:"Soundtrack",true);
        string jp=Settings.ComposerPreset(game,true), en=Settings.ComposerPreset(game,false);
        string automatic=T("composerAuto")+": "+Settings.ComposerPreset(game,cfg.UiLanguage=="ja");
        composer=Combo([automatic,jp,en,T("custom"),T("composerNone")],loaded?(cfg.ComposerMode=="none"?T("composerNone"):cfg.ComposerMode=="auto"?automatic:cfg.ComposerFor(game)):"",true);
        composer.DropDownWidth=440;
        foreach(var box in new[]{artist,album,genre,composer})
            box.SelectionChangeCommitted+=(_,_)=>{if(box.Text==T("custom")){box.Text="";box.Focus();}};
        Cell(meta,0,0,T("artist"),artist);Cell(meta,1,0,T("album"),album);Cell(meta,2,0,T("genre"),genre);
        cover=Combo(Array.Empty<string>(),loaded?cfg.Cover:"",true);Cell(meta,0,2,T("cover"),cover);
        void RefreshCovers()
        {
            string current=cover.Text;cover.Items.Clear();
            string folder=Resource("artwork");
            if(Directory.Exists(folder))foreach(string p in Directory.EnumerateFiles(folder)
                .Where(p=>new[]{".png",".jpg",".jpeg"}.Contains(Path.GetExtension(p).ToLowerInvariant())).Order())
                cover.Items.Add(p);
            cover.Text=current;
        }
        RefreshCovers();cover.DropDown+=(_,_)=>RefreshCovers();
        var cb=Btn("browse",()=>{using var d=new OpenFileDialog {Filter="Images|*.png;*.jpg;*.jpeg|All files|*.*"};if(d.ShowDialog(this)==DialogResult.OK)cover.Text=d.FileName;});
        meta.Controls.Add(cb,1,5);
        meta.Controls.Add(Btn("coverPreview",()=>{
            if(!File.Exists(cover.Text))throw new IOException(T("cover"));
            using var image=Image.FromFile(cover.Text);using var pic=new Bitmap(image);
            using var d=new Form{Text=T("cover"),Width=420,Height=420,StartPosition=FormStartPosition.CenterParent};
            d.Controls.Add(new PictureBox{Image=pic,SizeMode=PictureBoxSizeMode.Zoom,Dock=DockStyle.Fill});d.ShowDialog(this);
        }),2,5);
        Cell(meta,0,1,T("composer"),composer);meta.SetColumnSpan(composer,3);
        root.Controls.Add(Group("options",meta),0,2);
        var tg=Grid();tg.RowStyles.Add(new RowStyle(SizeType.Percent,100));tg.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        list=new ListView {Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,CheckBoxes=true,HideSelection=false};
        foreach(var (k,w) in new[]{("trackNo",75),("id",205),("title",540),("format",150)})list.Columns.Add(T(k),w);
        list.ClientSizeChanged+=(_,_)=>{if(list.Columns.Count==4)list.Columns[2].Width=Math.Max(210,list.ClientSize.Width-list.Columns[0].Width-list.Columns[1].Width-list.Columns[3].Width-26);};
        list.ItemChecked+=(_,_)=>{if(IsHandleCreated && count!=null && !count.IsDisposed)BeginInvoke(()=>UpdateCount());};
        list.DoubleClick+=async (_,_)=>await Preview();
        tg.Controls.Add(list,0,0);
        var bar=new FlowLayoutPanel {Dock=DockStyle.Fill,AutoSize=true,WrapContents=true};
        void CheckAll(bool b){foreach(ListViewItem it in list.Items)it.Checked=b;}
        bar.Controls.Add(Btn("allselect",()=>CheckAll(true)));bar.Controls.Add(Btn("clear",()=>CheckAll(false)));
        if(game!="DX")
        {
            var unused=new CheckBox{Text=T("unused"),Checked=cfg.ShowUnused,AutoSize=true};
            unused.CheckedChanged+=(_,_)=>{cfg.ShowUnused=unused.Checked;cfg.Save();RefreshList();};
            bar.Controls.Add(unused);
        }
        bar.Controls.Add(Btn("rescan",()=>_=Scan()));bar.Controls.Add(Btn("editTrack",EditTrack));
        bar.Controls.Add(Btn("listen",()=>_=Preview()));bar.Controls.Add(Btn("previewStop",()=>PlaySound(null,IntPtr.Zero,0)));
        bar.Controls.Add(Btn("saveTable",SaveTable));
        count=Label("0");bar.Controls.Add(count);tg.Controls.Add(bar,0,1);root.Controls.Add(Group("tracks",tg),0,3);
        var tabs=new TabControl {Dock=DockStyle.Fill};
        var a=new TabPage(T("details"));var l=new TabPage(T("looptab"));tabs.TabPages.Add(a);tabs.TabPages.Add(l);
        var ag=Grid(5);a.Controls.Add(ag);
        format=Combo(Formats,cfg.Format);rate=Combo([T("source"),"44100","48000"],cfg.SampleRate==0?T("source"):cfg.SampleRate.ToString());
        channels=Combo([T("source"),"1","2"],cfg.Channels==0?T("source"):cfg.Channels.ToString());
        bits=Combo([T("source"),"16","24","32"],cfg.BitDepth==0?T("source"):cfg.BitDepth.ToString());
        flac=Num(cfg.FlacLevel,0,8);mp3=Num(cfg.Mp3Bitrate,128,320);
        Cell(ag,0,0,T("format"),format);Cell(ag,1,0,T("rate"),rate);Cell(ag,2,0,T("channels"),channels);Cell(ag,3,0,T("bits"),bits);
        Cell(ag,0,1,"FLAC",flac);Cell(ag,1,1,"MP3 kbps",mp3);
        var lg=Grid(5);l.Controls.Add(lg);
        mode=Combo(Modes.Select(T),T(cfg.LoopMode switch {"Original"=>"original","Per track"=>"pertrack","Target"=>"target",_=>"common"}));
        repeat=Num(cfg.Repeats,1,32);minutes=Num((decimal)(cfg.TargetSeconds/60),0.1m,30,1);
        fade=Num((decimal)cfg.FadeSeconds,0,60,1);workers=Num(game=="Blue"?cfg.BlueWorkers:cfg.Workers,1,8);
        Cell(lg,0,0,T("loop"),mode);Cell(lg,1,0,T("repeat"),repeat);Cell(lg,2,0,T("targetmin"),minutes);
        Cell(lg,3,0,T("fade"),fade);
        if(game=="DX")lg.Controls.Add(Label(T("serial")),4,0);else Cell(lg,4,0,T("workers"),workers);
        root.Controls.Add(tabs,0,4);
        var actions=new FlowLayoutPanel {Dock=DockStyle.Fill,WrapContents=false};
        start=Btn("start",()=>_=ConvertAll());stop=Btn("stop",()=>{active?.Cancel();PlaySound(null,IntPtr.Zero,0);});stop.Enabled=false;
        actions.Controls.Add(start);actions.Controls.Add(stop);status=Label(T("ready"));actions.Controls.Add(status);
        progress=new ProgressBar {Width=240,Height=20,Margin=new Padding(10,6,2,2)};actions.Controls.Add(progress);
        actions.Controls.Add(Label(game=="Red"?T("warning"):""));root.Controls.Add(actions,0,5);
        var logs=Grid();log=new TextBox {Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill};
        logs.Controls.Add(log);root.Controls.Add(Group("log",logs),0,6);
        RefreshList();ApplyGate();ResumeLayout();
    }

    void ApplyGate()
    {
        for(int row=1;row<=6;row++)
        {
            var c=root.GetControlFromPosition(0,row);
            if(c!=null)c.Enabled=loaded;
        }
        ui.Enabled=active==null;titleLang.Enabled=loaded;
        gameBox.Enabled=active==null;
        start.Enabled=loaded && active==null;stop.Enabled=active!=null;
    }

    void ReadFields()
    {
        if(input==null || !loaded)return;
        cfg.LastGame=game;SetInput(input.Text.Trim());cfg.Output=output.Text.Trim();cfg.Cover=cover.Text.Trim();
        cfg.Artist=artist.Text;cfg.Album=album.Text;cfg.Genre=genre.Text;cfg.Format=format.Text;
        string chosen=composer.Text;
        if(chosen==T("composerAuto")+": "+Settings.ComposerPreset(game,cfg.UiLanguage=="ja"))cfg.ComposerMode="auto";
        else if(chosen==T("composerNone"))cfg.ComposerMode="none";
        else if(chosen==Settings.ComposerPreset(game,true))cfg.ComposerMode="ja";
        else if(chosen==Settings.ComposerPreset(game,false))cfg.ComposerMode="en";
        else {cfg.ComposerMode=string.IsNullOrWhiteSpace(chosen)?"none":"custom";cfg.ComposerCustom=chosen;}

        cfg.LoopMode=mode.SelectedIndex switch {0=>"Original",2=>"Per track",3=>"Target",_=>"Common"};
        cfg.Repeats=(int)repeat.Value;cfg.TargetSeconds=(double)minutes.Value*60;cfg.FadeSeconds=(double)fade.Value;
        if(game!="DX")
        {
            if(game=="Blue")cfg.BlueWorkers=(int)workers.Value;else cfg.Workers=(int)workers.Value;
        }
        cfg.SampleRate=int.TryParse(rate.Text,out int r)?r:0;
        cfg.Channels=int.TryParse(channels.Text,out int c)?c:0;cfg.BitDepth=int.TryParse(bits.Text,out int b)?b:0;
        cfg.FlacLevel=(int)flac.Value;cfg.Mp3Bitrate=(int)mp3.Value;
    }
    void BrowseInput()
    {
        if(active==null && loaded)_=SelectGame(game);
    }
    void BrowseFolder()
    {
        if(active!=null || !loaded)return;
        using var d=new FolderBrowserDialog();
        _=SelectGame(game,true,d.ShowDialog(this)==DialogResult.OK?d.SelectedPath:null);
    }
    string? ChooseInput(string selected)
    {
        bool folder=selected=="DX";
        if(selected=="Blue")
        {
            var choice=MessageBox.Show(this,T("fileOrFolder"),T("inputKind"),MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
            if(choice==DialogResult.Cancel)return null;
            folder=choice==DialogResult.No;
        }
        if(folder)
        {
            using var d=new FolderBrowserDialog{Description=T("input")};
            return d.ShowDialog(this)==DialogResult.OK?d.SelectedPath:null;
        }
        using(var d=new OpenFileDialog{
            Title=T("selectFile"),CheckFileExists=true,
            Filter=selected=="Red"?"GBA (*.gba)|*.gba":"NDS / SDAT (*.nds;*.sdat)|*.nds;*.sdat"})
            return d.ShowDialog(this)==DialogResult.OK?d.FileName:null;
    }
    void ResetSelection()
    {
        loaded=false;game="";tracks.Clear();Build();
    }
    internal async Task<bool> SelectGame(string selected,bool supplied=false,string? path=null,bool quiet=false)
    {
        if(active!=null || !Games.Contains(selected))return false;
        if(loaded){ReadFields();cfg.Save();}
        string old=game.Length>0?game:cfg.LastGame;
        loaded=false;game=selected;tracks.Clear();Build();
        string? chosen=supplied?path:ChooseInput(selected);
        if(string.IsNullOrWhiteSpace(chosen)){ResetSelection();return false;}
        return await LoadSelected(chosen,old,quiet);
    }
    internal async Task<string> RunProcess(string exe,IEnumerable<string> args,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var si=new ProcessStartInfo(exe) {UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,
            RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        foreach(string x in args)si.ArgumentList.Add(x);
        using var p=Process.Start(si)??throw new IOException("Process failed to start");
        var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();
        using var reg=ct.Register(()=>{try{if(!p.HasExited)p.Kill(true);}catch{}});
        await p.WaitForExitAsync(CancellationToken.None);string text=await stdout;string error=await stderr;
        ct.ThrowIfCancellationRequested();if(p.ExitCode!=0)throw new IOException(error.Length>0?error:text);
        return text;
    }
    async Task Scan()
    {
        if(active==null && loaded)await SelectGame(game,true,input.Text.Trim());
    }
    async Task<bool> LoadSelected(string chosen,string oldGame,bool quiet)
    {
        string selectedGame=game;string? error=null;List<Track> found=[];
        active=new CancellationTokenSource();var token=active.Token;SetBusy(true);
        try
        {
            string path=Path.GetFullPath(chosen);
            if(selectedGame=="DX")
            {
                if(!Directory.Exists(path))throw new IOException("DX requires a local audio folder.");
                string json=await RunProcess(DxExe,["scan","--input",path],active.Token);
                var clips=JsonNode.Parse(json)!["clips"]!.AsArray();found=[];
                foreach(var n in clips)
                    if(n!=null && n["id"]!.ToString().StartsWith("BGM_",StringComparison.OrdinalIgnoreCase))found.Add(new Track("DX",n["id"]!.ToString(),n["path"]!.ToString(),"Unity/AudioClip",
                        "Loop: "+n["loop_state"]+" · "+n["codec"],LoopStart:n["loop_start"]?.GetValue<long?>() is long ls && n["rate"]!.GetValue<int>()>0 ? ls/(double)n["rate"]!.GetValue<int>() : null,
                        IsLoop:n["loop_state"]?.ToString() switch {"loop"=>true,"once"=>false,_=>(bool?)null}));
            }
            else
            {
                string ext=Path.GetExtension(path).ToLowerInvariant();
                if(selectedGame=="Red" && (!File.Exists(path)||ext!=".gba"))throw new IOException("Red requires a GBA file.");
                if(selectedGame=="Red")await Task.Run(()=>MgbaBackend.ValidateRom(path),token);
                if(selectedGame=="Blue" && !Directory.Exists(path) && (!File.Exists(path)||ext is not (".nds" or ".sdat")))
                    throw new IOException("Blue requires an NDS / SDAT file or a supported folder.");
                found=await Task.Run(()=>Inspect.Scan(path).Where(t=>t.Game==selectedGame &&
                    (selectedGame=="Red"?t.Player==0&&MgbaBackend.Supports(t.Id):t.Format=="SDAT/SSEQ")).ToList(),token);
            }
            found=FinalCatalog.Apply(selectedGame,found);
            token.ThrowIfCancellationRequested();
            if(found.Count==0)throw new IOException("No supported tracks found");
            SetInput(path);cfg.LastGame=selectedGame;
            if(cfg.Album==AlbumPreset(oldGame))cfg.Album=AlbumPreset(selectedGame);
            tracks.Clear();tracks.AddRange(found);loaded=true;cfg.Save();
        }
        catch(OperationCanceledException){error=T("stop");}
        catch(Exception e){error=e.Message;}
        finally{active.Dispose();active=null;}
        if(error!=null)
        {
            ResetSelection();Log(error);
            if(!quiet && error!=T("stop"))MessageBox.Show(this,error,T("error"));
            return false;
        }
        Build();Log($"{selectedGame}: {found.Count}");return true;
    }
    string OverrideKey(Track t)=>Key(t)+":"+ActiveTitleLanguage;
    Track Display(Track t)
    {
        var original=FinalCatalog.Display(t,ActiveTitleLanguage);
        return cfg.TitleOverrides.TryGetValue(OverrideKey(t),out string? title)&&!string.IsNullOrWhiteSpace(title)?original with {Title=title,Status="user_override",TitleSource="User title override; base: "+original.TitleSource}:original;
    }
    string Candidate(Track t) => "";
    void RefreshList(bool preserveSelection=false)
    {
        if(list==null || list.IsDisposed)return;
        var check=preserveSelection?list.Items.Cast<ListViewItem>().ToDictionary(x=>Key((Track)x.Tag!),x=>x.Checked):new Dictionary<string,bool>();
        string? selected=preserveSelection && list.SelectedItems.Count>0?Key((Track)list.SelectedItems[0].Tag!):null;
        list.BeginUpdate();list.Items.Clear();
        foreach(var raw in tracks.Where(t=>cfg.ShowUnused || !t.OptionalUnused))
        {
            var t=Display(raw);var item=new ListViewItem(t.TrackNo.ToString()){Tag=raw,Checked=check.GetValueOrDefault(Key(raw),true)};
            foreach(var v in new[]{t.Id,t.Title,t.Format})
                item.SubItems.Add(v);
            list.Items.Add(item);if(Key(raw)==selected)item.Selected=true;
        }
        list.EndUpdate();UpdateCount();
    }
    void UpdateCount(){if(count!=null && list!=null)count.Text=$"{list.CheckedItems.Count} / {list.Items.Count}";}
    readonly string logName=DateTime.Now.ToString("yyyyMMdd_HHmmss")+"_"+Environment.ProcessId+".log";
    bool logWriteFailed;
    void SetUiLanguage(string language)
    {
        ReadFields();cfg.UiLanguage=language;cfg.Save();Build();
    }
    internal void TestUiLanguage(string language)=>SetUiLanguage(language);
    internal bool UiLanguageEnabled=>ui.Enabled;
    internal string CurrentUiLanguage=>cfg.UiLanguage;
    internal string SelectedUiLanguage=>Languages.Codes[ui.SelectedIndex];
    internal string CurrentTitleLanguage=>ActiveTitleLanguage;
    internal string TestOutputPath()=>Snapshot().Output;
    internal int TestWorkerCount(){ReadFields();return game=="Blue"?cfg.BlueWorkers:cfg.Workers;}
    void Log(string s)
    {
        if(log!=null)log.AppendText(s+Environment.NewLine);
        if(logWriteFailed)return;
        try
        {
            string dir=Environment.GetEnvironmentVariable("PMD_REDBLUE_SETTINGS") is string test
                ? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(test))!,"logs")
                : Path.Combine(AppContext.BaseDirectory,"logs");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir,logName),DateTime.Now.ToString("O")+" "+s+Environment.NewLine);
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException)
        {logWriteFailed=true;if(log!=null)log.AppendText("Log file unavailable: "+e.Message+Environment.NewLine);}
    }
    void SetBusy(bool busy)
    {
        ApplyGate();
        start.Enabled=loaded && !busy;stop.Enabled=busy;gameBox.Enabled=!busy;input.Enabled=loaded && !busy;
        ui.Enabled=!busy;titleLang.Enabled=list.Enabled=loaded && !busy;
        if(busy && !loaded)root.GetControlFromPosition(0,5)!.Enabled=true;
        status.Text=T(busy?"working":"ready");UseWaitCursor=busy;
    }
    Track? Selected()=>list.SelectedItems.Count>0?(Track?)list.SelectedItems[0].Tag:null;
    void ShowWiki(bool test=false,string? imagePath=null)
    {
        if(!loaded || active!=null)return;
        var t=Selected();if(t==null)return;
        string key=t.Game.ToLowerInvariant()+":"+(t.Game=="Blue"?"sound:":"")+t.Id;
        using var d=new Form {Text=T("wikiReference")+" · "+t.Id,Width=760,Height=530,
            StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false};
        var box=new TextBox {Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,
            Font=new Font("Segoe UI",10),Text=WikiReference.Format(wiki,key,cfg.UiLanguage)};
        box.BackColor=Color.White;
        var panel=new Panel {Dock=DockStyle.Fill,Padding=new Padding(12),BackColor=Color.WhiteSmoke};
        panel.Controls.Add(box);d.Controls.Add(panel);
        d.Shown+=(_,_)=>{box.Select(0,0);box.ScrollToCaret();};
        using var timer=new System.Windows.Forms.Timer {Interval=250};
        if(test)
        {
            bool captured=false;
            d.Shown+=(_,_)=>timer.Start();
            timer.Tick+=(_,_)=>{
                if(!captured && imagePath!=null)
                {
                    using var bmp=new Bitmap(d.Width,d.Height);
                    d.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));
                    bmp.Save(imagePath,System.Drawing.Imaging.ImageFormat.Png);
                    captured=true;return;
                }
                timer.Stop();d.Close();
            };
        }
        d.ShowDialog(this);
    }
    void Attach()
    {
        if(!loaded || active!=null)return;
        var t=Selected();if(t==null || t.Game=="DX")return;
        using var d=new OpenFileDialog {Filter="PCM WAV|*.wav"};
        if(d.ShowDialog(this)!=DialogResult.OK)return;
        Audio.Probe(d.FileName);cfg.RenderedFiles[Key(t)]=d.FileName;cfg.Save();Log(Key(t)+" · "+d.FileName);
    }
    void EditTrack()
    {
        if(!loaded || active!=null)return;
        var t=Selected();if(t==null)return;var display=Display(t);string key=Key(t);
        using var d=new Form {Text=key+" · "+T("editTrack"),Width=660,Height=330,StartPosition=FormStartPosition.CenterParent};
        var g=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,Padding=new Padding(12)};
        g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,32));g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,68));
        var title=Entry(display.Title);
        title.MaxLength=240;
        title.PlaceholderText=FinalCatalog.Display(t,ActiveTitleLanguage).Title;
        var passes=Num(cfg.TrackRepeats.GetValueOrDefault(key,cfg.Repeats),1,32);
        var loop=Entry(cfg.LoopStarts.TryGetValue(key,out double ls)?ls.ToString(System.Globalization.CultureInfo.InvariantCulture):"");
        var fields=new List<(string,Control)>{(T("title"),title),(T("repeat"),passes)};
        if(t.Game!="DX")fields.Add((T("loopstart"),loop));
        int i=0;foreach(var (label,c) in fields)
        {g.Controls.Add(Label(label),0,i);g.Controls.Add(c,1,i++);}
        var restore=Btn("restoreTitle",()=>title.Text=FinalCatalog.Display(t,ActiveTitleLanguage).Title);
        g.Controls.Add(restore,1,i++);d.Controls.Add(g);var save=Btn("save",()=>{
            if(title.Text.IndexOfAny(new[]{'\r','\n','\t'})>=0)throw new ArgumentException(T("title"));
            if(loop.Text.Length>0 && (!double.TryParse(loop.Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double v)||!double.IsFinite(v)||v<0))
                throw new ArgumentException(T("loopstart"));
            string proposed=title.Text.Trim();
            if(string.IsNullOrEmpty(proposed)||proposed==FinalCatalog.Display(t,ActiveTitleLanguage).Title)cfg.TitleOverrides.Remove(OverrideKey(t));
            else cfg.TitleOverrides[OverrideKey(t)]=proposed;
            cfg.TrackRepeats[key]=(int)passes.Value;
            if(loop.Text.Length==0)cfg.LoopStarts.Remove(key);else cfg.LoopStarts[key]=double.Parse(loop.Text,System.Globalization.CultureInfo.InvariantCulture);
            cfg.Save();d.Close();RefreshList(true);
        });
        save.Dock=DockStyle.Bottom;d.Controls.Add(save);save.BringToFront();d.ShowDialog(this);
    }
    void SaveTable()
    {
        if(!loaded || active!=null)return;
        using var d=new SaveFileDialog {Filter="TSV|*.tsv",FileName="Rescue_matches.tsv",OverwritePrompt=false};
        if(d.ShowDialog(this)!=DialogResult.OK)return;
        WriteTable(d.FileName);
    }
    void WriteTable(string fileName)
    {
        using var w=new StreamWriter(new FileStream(fileName,FileMode.CreateNew,FileAccess.Write),new UTF8Encoding(true));
        static string Q(string x)=>x.Replace('\t',' ').Replace('\r',' ').Replace('\n',' ');
        w.WriteLine("game\ttrack_no\tid\tlanguage\ttitle\tpaired_id\tloop_start_seconds\tpasses\twav_a\twav_b");
        foreach(var raw in tracks)
        {
            var t=Display(raw);string key=Key(raw);
            string pair=cfg.Pairings.GetValueOrDefault(key)??cfg.Pairings.FirstOrDefault(x=>x.Value==key).Key??"";
            string loop=cfg.LoopStarts.TryGetValue(key,out double s)?s.ToString(System.Globalization.CultureInfo.InvariantCulture):"";
            w.WriteLine(string.Join("\t",new[]{t.Game,t.TrackNo.ToString(),t.Id,ActiveTitleLanguage,t.Title,pair,loop,
                cfg.TrackRepeats.GetValueOrDefault(key,cfg.Repeats).ToString(),cfg.RenderedFiles.GetValueOrDefault(key,""),
                cfg.AlternateFiles.GetValueOrDefault(key,"")}.Select(Q)));
        }
    }
    async Task Compare()
    {
        if(!loaded || active!=null)return;
        ReadFields();
        if(!File.Exists(cfg.RedInput)||(!File.Exists(cfg.BlueInput)&&!Directory.Exists(cfg.BlueInput))){Log(T("input")+" · Red / Blue");return;}
        List<Track> red,blue;
        try
        {
            red=await Task.Run(()=>FinalCatalog.Apply("Red",Inspect.Scan(cfg.RedInput).Where(t=>t.Game=="Red"&&t.Player==0)));
            blue=await Task.Run(()=>FinalCatalog.Apply("Blue",Inspect.Scan(cfg.BlueInput).Where(t=>t.Game=="Blue"&&t.Format=="SDAT/SSEQ")));
            if(red.Count==0||blue.Count==0)throw new IOException("No tracks");
        }
        catch(Exception e){Log(e.Message);return;}
        using var d=new Form {Text=T("compare"),Width=760,Height=330,StartPosition=FormStartPosition.CenterParent};
        var g=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,Padding=new Padding(12)};
        g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,22));g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,78));
        d.Controls.Add(g);
        var r=Combo(red.Select(t=>t.Id+"  "+Display(t).Title),"");
        var b=Combo(blue.Select(t=>t.Id+"  "+Display(t).Title),"");
        g.Controls.Add(Label("Red"),0,0);g.Controls.Add(r,1,0);
        g.Controls.Add(Label("Blue"),0,1);g.Controls.Add(b,1,1);
        using var cancel=new CancellationTokenSource();
        var bar=new FlowLayoutPanel {Dock=DockStyle.Fill,AutoSize=true};
        async Task Play(Track t,bool alt)
        {
            try
            {
                var map=alt?cfg.AlternateFiles:cfg.RenderedFiles;
                string? path=map.GetValueOrDefault(Key(t));
                if(path==null||!File.Exists(path))
                {
                    if(alt){Log(T("alternate"));return;}
                    path=Path.Combine(Path.GetTempPath(),"pmd-compare-"+Guid.NewGuid().ToString("N")+".wav");
                    await Backend.Render(t,path,new Settings{LoopMode="Target",TargetSeconds=30,FadeSeconds=.02},cancel.Token);
                    tempPreviews.Add(path);
                }
                if(!cancel.IsCancellationRequested)PlaySound(path,IntPtr.Zero,1|2|0x20000);
            }catch(Exception e){if(!cancel.IsCancellationRequested)Log(e.Message);}
        }
        foreach(var (label,isRed,alt) in new[]{("▶ Red A",true,false),("▶ Red B",true,true),("▶ Blue A",false,false),("▶ Blue B",false,true)})
            bar.Controls.Add(BtnLiteral(label,()=>_=Play(isRed?red[r.SelectedIndex]:blue[b.SelectedIndex],alt)));
        foreach(var (label,isRed) in new[]{("Red B",true),("Blue B",false)})
            bar.Controls.Add(BtnLiteral(T("attach")+" "+label,()=>{
                using var f=new OpenFileDialog{Filter="PCM WAV|*.wav"};if(f.ShowDialog(d)!=DialogResult.OK)return;
                Audio.Probe(f.FileName);cfg.AlternateFiles[Key(isRed?red[r.SelectedIndex]:blue[b.SelectedIndex])]=f.FileName;cfg.Save();
            }));
        bar.Controls.Add(Btn("stop",()=>PlaySound(null,IntPtr.Zero,0)));
        bar.Controls.Add(Btn("save",()=>{cfg.Pairings[Key(red[r.SelectedIndex])]=Key(blue[b.SelectedIndex]);cfg.Save();d.Close();}));
        g.Controls.Add(bar,1,2);
        d.FormClosed+=(_,_)=>{cancel.Cancel();PlaySound(null,IntPtr.Zero,0);};d.ShowDialog(this);
    }
    Button BtnLiteral(string text,Action action)
    {
        var b=new Button {Text=text,AutoSize=true};b.Click+=(_,_)=>{try{action();}catch(Exception e){Log(e.Message);}};return b;
    }
    Settings Snapshot()
    {
        ReadFields();
        var c=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(cfg))!;
        c.Output=Path.Combine(Path.GetFullPath(c.Output),"output");
        c.Ffmpeg=Resource(@"tools\ffmpeg.exe");
        return c;
    }
    internal static void CheckDestination(string src,string dest)
    {
        if(string.IsNullOrWhiteSpace(dest))throw new IOException("Output folder is missing");
        string input=Path.GetFullPath(src).TrimEnd(Path.DirectorySeparatorChar);
        string output=Path.GetFullPath(dest).TrimEnd(Path.DirectorySeparatorChar);
        if(output.Equals(input,StringComparison.OrdinalIgnoreCase) ||
            (Directory.Exists(input) && output.StartsWith(input+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)) ||
            output.Split(Path.DirectorySeparatorChar).Any(x=>x.Equals("romfs",StringComparison.OrdinalIgnoreCase)))
            throw new IOException("Output must be outside the input and RomFS");
    }
    internal Task<string> ConvertDx(Track t,Settings c,string destination,int number,CancellationToken ct)
        =>DxBackend.Convert(t,c,destination,number,ct);
    async Task ConvertAll()
    {
        if(!loaded || active!=null)return;
        var selected=list.CheckedItems.Cast<ListViewItem>().Select(x=>(Track)x.Tag!).ToList();
        if(selected.Count==0)return;
        var c=Snapshot();string src=InputPath();var display=selected.Select(Display).ToList();
        try{CheckDestination(src,c.Output);if(string.IsNullOrWhiteSpace(src))throw new IOException("Input is missing");}
        catch(Exception e){MessageBox.Show(this,e.Message,T("error"));return;}
        var numbers=tracks.ToDictionary(Key,t=>t.TrackNo);
        active=new CancellationTokenSource();var ct=active.Token;SetBusy(true);progress.Maximum=display.Count;progress.Value=0;
        int ok=0,failed=0,done=0;
        try
        {
            await Parallel.ForEachAsync(display,new ParallelOptions {MaxDegreeOfParallelism=game=="DX"?1:game=="Blue"?c.BlueWorkers:c.Workers,CancellationToken=ct},
                async (t,token)=>{
                    string message;
                    try
                    {
                        string path=t.Game=="DX"?await ConvertDx(t,c,c.Output,numbers[Key(t)],token):
                            await Audio.Export(t,c,numbers[Key(t)],token);
                        Interlocked.Increment(ref ok);message="OK  "+path+
                            (t.Game=="DX" && t.LoopStart==null?" · original audio (no verified loop)":"");
                    }
                    catch(OperationCanceledException){throw;}
                    catch(Exception e){Interlocked.Increment(ref failed);message=Key(t)+"  "+e.Message;}
                    int n=Interlocked.Increment(ref done);
                    if(!IsDisposed)BeginInvoke(()=>{Log(message);progress.Value=Math.Min(n,progress.Maximum);});
                });
        }
        catch(OperationCanceledException){Log(T("stop"));}
        catch(Exception e){Log(e.Message);}
        finally{active.Dispose();active=null;SetBusy(false);cfg.Save();Log($"OK {ok} / Error {failed}");}
    }
    async Task Preview()
    {
        var raw=Selected();if(!loaded || raw==null || active!=null)return;
        var t=Display(raw);var c=Snapshot();active=new CancellationTokenSource();SetBusy(true);
        string path=Path.Combine(Path.GetTempPath(),"pmd-preview-"+Guid.NewGuid().ToString("N")+".wav");
        try
        {
            if(c.RenderedFiles.TryGetValue(Key(t),out var attached) && File.Exists(attached))
                path=attached;
            else if(t.Game=="DX")
            {
                string dir=Path.Combine(Path.GetTempPath(),"pmd-dx-preview-"+Guid.NewGuid().ToString("N"));
                c.Format="WAV";c.LoopMode="Original";path=await ConvertDx(t,c,dir,1,active.Token);
                tempPreviews.Add(path);previewDirs.Add(dir);
            }
            else
            {
                await Backend.Render(t,path,new Settings {LoopMode="Target",TargetSeconds=30,FadeSeconds=0.02},active.Token);
                tempPreviews.Add(path);
            }
            if(!PlaySound(path,IntPtr.Zero,1|2|0x20000))throw new IOException("Playback failed");
        }
        catch(OperationCanceledException){Log(T("stop"));}
        catch(Exception e){Log(e.Message);}
        finally{active.Dispose();active=null;SetBusy(false);}
    }
    public void ShowDemo(string g)
    {
        loaded=true;game=g;tracks.Clear();
        SetInput(g=="DX"?@"C:\Games\RescueTeamDX\ab":g=="Red"?@"C:\Games\Red.gba":@"C:\Games\Blue.nds");
        cfg.Output=@"C:\Music\PMD";cfg.Album=AlbumPreset(g);
        tracks.AddRange(FinalCatalog.Entries.Where(e=>e.Game==g).OrderBy(e=>e.TrackNo)
            .Select(e=>new Track(g,e.Id,"",g=="Red"?"MP2K":g=="Blue"?"SDAT/SSEQ":"Unity/AudioClip","Demo",TrackNo:e.TrackNo,OptionalUnused:e.OptionalUnused)));
        Build();
    }
    public void ShowLoopDemo()=>root.Controls.OfType<TabControl>().Single().SelectedIndex=1;
    internal (bool Loaded,string Game,int Tracks,bool SettingsEnabled,bool GameEnabled,string Input) GateState =>
        (loaded,game,tracks.Count,start.Enabled || output.Enabled || list.Enabled || titleLang.Enabled,
            gameBox.Enabled,loaded?InputPath():"");
    internal int VisibleTrackCount=>list.Items.Count;
    internal void SetUnusedForTest(bool value){cfg.ShowUnused=value;RefreshList();}
}
