namespace RedBlue;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if((args.Length==5 && args[0]=="--final-verify") || (args.Length==8 && args[0]=="--final-export"))
        {
            string dir=Path.GetFullPath(args[1]);
            if(Directory.Exists(dir)||File.Exists(dir)){Environment.ExitCode=2;return;}
            WindowsFormsSynchronizationContext.AutoInstall=false;
            SynchronizationContext.SetSynchronizationContext(null);
            Directory.CreateDirectory(dir);
            try
            {
                if(args[0]=="--final-verify")FinalValidation.Run(dir,args[2],args[3],args[4]).GetAwaiter().GetResult();
                else
                {
                    int passes=int.Parse(args[7]);
                    if(passes is <1 or >32 || args[2] is not ("Red" or "Blue" or "DX") || args[6] is not ("WAV" or "FLAC" or "MP3" or "ALAC"))
                        throw new ArgumentException("Invalid export parameters");
                    string file=FinalValidation.Export(dir,args[2],args[3],args[4],args[5],args[6],passes).GetAwaiter().GetResult();
                    File.WriteAllText(Path.Combine(dir,"result.json"),System.Text.Json.JsonSerializer.Serialize(new{file,bytes=new FileInfo(file).Length},new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
                }
            }
            catch(Exception e){File.WriteAllText(Path.Combine(dir,"fatal.txt"),e.ToString());Environment.ExitCode=1;}
            return;
        }
        if(args.Length==5 && args[0]=="--gate-test")
        {
            string dir=Path.GetFullPath(args[1]);
            if(Directory.Exists(dir)||File.Exists(dir)){Environment.ExitCode=2;return;}
            Directory.CreateDirectory(dir);
            Environment.SetEnvironmentVariable("PMD_REDBLUE_SETTINGS",Path.Combine(dir,"settings.json"));
            File.WriteAllText(Path.Combine(dir,"settings.json"),System.Text.Json.JsonSerializer.Serialize(
                new Settings{LastGame="Red",RedInput=args[2],BlueInput=args[3],DxInput=args[4]}));
            using var context=new WindowsFormsSynchronizationContext();
            SynchronizationContext.SetSynchronizationContext(context);
            using var f=new MainForm();
            using var loop=new ApplicationContext();
            context.Post(async _=>{
                try{await GateTests.Run(f,dir,args[2],args[3],args[4]);}
                catch(Exception e){File.WriteAllText(Path.Combine(dir,"fatal.txt"),e.ToString());Environment.ExitCode=1;}
                finally{loop.ExitThread();}
            },null);
            Application.Run(loop);return;
        }
        if(args.Length==2 && args[0]=="--capture")
        {
            if(Directory.Exists(args[1])||File.Exists(args[1])){Environment.ExitCode=2;return;}
            Directory.CreateDirectory(args[1]);
            Environment.SetEnvironmentVariable("PMD_REDBLUE_SETTINGS",Path.Combine(Path.GetFullPath(args[1]),"capture-settings.json"));
            using var f=new MainForm(true);
            f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-20000,-20000);f.ShowInTaskbar=false;
            try
            {
                f.Show();Application.DoEvents();f.PerformLayout();
                using(var locked=new Bitmap(f.Width,f.Height))
                {
                    f.DrawToBitmap(locked,new Rectangle(0,0,locked.Width,locked.Height));
                    locked.Save(Path.Combine(args[1],"Locked.png"),System.Drawing.Imaging.ImageFormat.Png);
                }
                foreach(string game in new[]{"Red","Blue","DX"})
                {
                    f.ShowDemo(game);
                    Application.DoEvents();f.PerformLayout();f.Refresh();Application.DoEvents();
                    using var bmp=new Bitmap(f.Width,f.Height);
                    f.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));
                    bmp.Save(Path.Combine(args[1],game+".png"),System.Drawing.Imaging.ImageFormat.Png);
                    f.ShowLoopDemo();f.PerformLayout();f.Refresh();Application.DoEvents();
                    using var loop=new Bitmap(f.Width,f.Height);
                    f.DrawToBitmap(loop,new Rectangle(0,0,loop.Width,loop.Height));
                    loop.Save(Path.Combine(args[1],game+"_Loop.png"),System.Drawing.Imaging.ImageFormat.Png);
                }
                f.Close();
            }
            catch(Exception e){File.WriteAllText(Path.Combine(args[1],"fatal.txt"),e.ToString());Environment.ExitCode=1;}
            return;
        }
        Application.Run(new MainForm());
    }
}
