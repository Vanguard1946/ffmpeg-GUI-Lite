using System;
using System.Windows.Forms;
using System.Threading;
using System.Drawing;
using System.Diagnostics;
using System.Reflection;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LightConvert {
class Test {
    static MainWindow win;
    static T Get<T>(string name){return (T)typeof(MainWindow).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(win);}
    static void Click(string name){Get<ActionButton>(name).PerformClick();Application.DoEvents();}
    static void Choose(string name,string value){Get<ComboBox>(name).SelectedItem=value;Application.DoEvents();}
    static void Check(bool ok,string desc) {if(!ok)throw new Exception("FAIL "+desc);Console.WriteLine("OK "+desc);}
    static void Wait() {
        var time=Stopwatch.StartNew();
        do{
            Application.DoEvents();Thread.Sleep(10);
            if(time.ElapsedMilliseconds>30000)throw new Exception("Timeout");
        }while(Get<bool>("detecting")||Get<bool>("busy")||Get<bool>("probing"));
        Application.DoEvents();
    }
    static void Shot(Form w,string path){
        Application.DoEvents();
        using(var img=new Bitmap(w.Width,w.Height)){w.DrawToBitmap(img,new Rectangle(0,0,w.Width,w.Height));img.Save(path+".png");}
    }
    [STAThread]public static int Main(string[] args) {
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        int code=1;
        var loop=new ApplicationContext();
        using(var host=new Control()){
            var handle=host.Handle;
            host.BeginInvoke(new Action(delegate{code=Run();loop.ExitThread();}));
            Application.Run(loop);
        }
        return code;
    }
    static int Luma(Tools t,string file,string at) {
        var s=Runner.Run(t.FFmpeg,new[]{"-v","error","-ss",at,"-i",file,"-vf","crop=40:40,signalstats,metadata=print:key=lavfi.signalstats.YAVG:file=-","-frames:v","1","-an","-f","null","-"},null,null,10000);
        return (int)double.Parse(s.Split('\n').First(x=>x.Contains("YAVG=")).Split('=')[1],System.Globalization.CultureInfo.InvariantCulture);
    }
    static void RunMergeTests(Tools t,string target,List<FileRow> rows,string music) {
        string red=Path.GetFullPath("红色 O'Brien.mp4"),green=Path.GetFullPath("绿色 & 音轨.mp4"),blue=Path.GetFullPath("蓝色 无声.mp4");
        Click("navMerge");
        win.AddPaths(new[]{red});Wait();Check(!Get<ActionButton>("go").Enabled,"one clip blocked");
        win.AddPaths(new[]{music});Wait();Check(!Get<ActionButton>("go").Enabled,"audio-only clip blocked");
        rows[1].Remove();
        win.AddPaths(new[]{blue,green});Wait();Choose("mergeMethod",Merge.Fast);
        Check(!Get<ActionButton>("go").Enabled,"fast merge mismatch blocked");
        Choose("mergeMethod",Merge.Compatible);
        Click("down");Check(rows[0].Item.Path==blue,"move down");
        Click("up");Check(rows[0].Item.Path==red,"move up");
        Click("down");
        Shot(win,"merge");
        Click("go");Wait();
        if(!rows[0].Item.Done)Console.WriteLine(rows[0].Item.Error);
        Check(rows.All(r=>r.Item.Done) && Path.GetFileName(rows[0].Item.Destination)=="输出_蓝色 无声.mp4","compatible merge filename");
        string output=rows[0].Item.Destination;
        var data=Media.Read(t.FFprobe,output,null);
        Check(data.Width==240 && data.Height==320 && data.Audio>=0 && Math.Abs(data.Duration-3.6)<0.12,"duration, dimensions, sound");
        Check(Luma(t,output,"0.4")<50 && Luma(t,output,"1.6")>70,"picture order after reorder");
        Click("go");Click("go");Wait();
        Check(rows[0].Item.Status=="已停止" && !Directory.EnumerateFiles(target,".light-*").Any(),"merge cancel and cleanup");
        Click("clear");win.AddPaths(new[]{red,green});Wait();
        Choose("mergeMethod",Merge.Fast);Choose("mergeFormat","MKV");
        Check(Get<ActionButton>("go").Enabled,"compatible fast mode");
        Click("go");Wait();
        if(!rows[0].Item.Done)Console.WriteLine(rows[0].Item.Error);
        Check(rows[0].Item.Done && Math.Abs(Media.Read(t.FFprobe,rows[0].Item.Destination,null).Duration-2.4)<0.14,"fast merge with apostrophe and ampersand");
        Click("go");Wait();
        Check(Path.GetFileName(rows[0].Item.Destination)=="输出_红色 O'Brien (1).mkv","merge collision");
        var pts=Runner.Run(t.FFprobe,new[]{"-v","error","-select_streams","a:0","-show_entries","packet=pts_time","-of","csv=p=0",rows[0].Item.Destination},null,null,10000)
                .Split('\n').Select(s=>s.Split(',')[0].Trim()).Where(s=>s.Length>0).Select(s=>double.Parse(s,System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            Check(pts.Length>5 && pts.Skip(1).Zip(pts,(b,a)=>b>a).All(x=>x),"increasing AAC timestamps");
            Choose("mergeFormat","MP4");Click("go");Wait();
            Check(rows[0].Item.Done && Math.Abs(Media.Read(t.FFprobe,rows[0].Item.Destination,null).Duration-2.4)<0.14,"fast MP4");
            Click("clear");win.AddPaths(new[]{blue,Path.GetFullPath("黄色 无声.mp4")});Wait();
        Choose("mergeMethod",Merge.Compatible);Choose("mergeFormat","MOV");
        Click("go");Wait();
        Check(rows[0].Item.Done && Media.Read(t.FFprobe,rows[0].Item.Destination,null).Audio<0,"silent-only merge");
        Click("clear");Click("navVideo");
    }
    static int Run() {
        try {
            Application.ThreadException+=delegate(object s, ThreadExceptionEventArgs e){Console.WriteLine("UI ERR "+e.Exception);};Control.CheckForIllegalCrossThreadCalls=true;
            string root=AppDomain.CurrentDomain.BaseDirectory;Directory.SetCurrentDirectory(root);
            string video=Path.GetFullPath("中文 视频 & test.mkv"),music=Path.GetFullPath("音乐.wav");
            var t=Tools.Detect("","");
            Check(Tools.Detect(Path.GetDirectoryName(t.FFmpeg),"").FFprobe==t.FFprobe,"manual directory + sibling probe");
            bool bad=false;try{Tools.Detect(Path.Combine(root,"nonexistent.exe"),"");}catch{bad=true;}Check(bad,"invalid manual path");
            new Preferences{FFmpeg=t.FFmpeg,FFprobe=""}.Save(Preferences.FileName);
            Check(Preferences.Read(Preferences.FileName).FFmpeg==t.FFmpeg,"saved path");
            var target=Path.Combine(root,"results "+DateTime.Now.ToString("HHmmssfff"));Directory.CreateDirectory(target);
            win=new MainWindow(new string[0]);win.Opacity=0;win.ShowInTaskbar=false;win.Show();Wait();
            Check(Get<Tools>("tools")!=null,"auto detection in UI");
            Shot(win,"main");
            win.AddPaths(new[]{video,video,music});Wait();
            var rows=Get<List<FileRow>>("files");
            Check(rows.Count==2 && rows.All(x=>x.Item.Data!=null),"ffprobe + unicode + deduplication");
            Choose("vq",Plan.Target);Get<TextBox>("bitrate").Text="512";Choose("vh","480p");Choose("vr","25");
            Get<TextBox>("output").Text=target;
            Shot(win,"queue");
            Click("go");Wait();
            Console.WriteLine(rows[0].Item.Error);
            Check(rows[0].Item.Done && rows[1].Item.Error!="","video queue including incompatible item");
            Check(Path.GetFileName(rows[0].Item.Destination)=="输出_中文 视频 & test.mp4","video prefix");
            var got=Media.Read(t.FFprobe,rows[0].Item.Destination,null);
            Console.WriteLine(got.Summary);
            Check(Get<TextBox>("bitrate").Text=="512" && got.VideoCodec=="H264" && got.AudioCodec=="AAC" && got.Details.Contains("480") && got.Details.Contains("25 fps"),"MP4 H.264/AAC resolution and fps");
            Click("navAudio");Choose("ab","192");Shot(win,"audio");
            Click("go");Wait();
            Check(rows.All(r=>Path.GetFileName(r.Item.Destination).StartsWith("输出_")),"audio prefix");
            Check(rows.All(r=>r.Item.Done && Media.Read(t.FFprobe,r.Item.Destination,null).Details.Contains("192 kbps")),"batch extract and transcode MP3");
            Click("go");Wait();Check(rows.All(r=>r.Item.Destination.EndsWith(" (1).mp3")),"never overwrite");
            Click("navInfo");Check(Get<int>("mode")==2,"info tab");Shot(win,"info");
            Click("navVideo");Choose("ve",Plan.Copy);Choose("va",Plan.Copy);Click("go");Wait();
            Check(rows[0].Item.Done && Media.Read(t.FFprobe,rows[0].Item.Destination,null).Details.Contains("360"),"copy audio and video");
            var dialog=new SettingsWindow(Preferences.Read(Preferences.FileName),t);dialog.Opacity=0;dialog.ShowInTaskbar=false;dialog.Show();Shot(dialog,"paths");
            dialog.Controls.OfType<ActionButton>().Single(b=>b.Text=="保存").PerformClick();
            var timer=Stopwatch.StartNew();while(dialog.Visible && timer.ElapsedMilliseconds<5000){Application.DoEvents();Thread.Sleep(10);}
            Check(dialog.Result!=null && dialog.Result.FFprobe==t.FFprobe,"settings validation and save");
            dialog.Dispose();
            Click("clear");RunMergeTests(t,target,rows,music);win.AddPaths(new[]{video});Wait();
            win.Size=win.MinimumSize;Application.DoEvents();Shot(win,"small");
            Choose("ve","H.265");Choose("vh","2160p");Click("go");Click("go");Wait();
            Check(!Directory.EnumerateFiles(target,".light-*").Any() && rows[0].Item.Status=="已停止","cancel and cleanup");
            Click("clear");Check(rows.Count==0,"clear");
            win.AddPaths(new[]{video});Wait();
            Choose("vh",Plan.Keep);Choose("vr",Plan.Keep);Choose("vq","均衡");Choose("va","AAC");Choose("ve","H.264");
            foreach(string fmt in Plan.VideoFormats) {
                Choose("vf",fmt);Click("go");Wait();
                if(!rows[0].Item.Done)Console.WriteLine(rows[0].Item.Error);
                Check(rows[0].Item.Done && Media.Read(t.FFprobe,rows[0].Item.Destination,null).Video>=0,"video "+fmt);
            }
            Choose("vf","MP4");Choose("ve","H.265");Click("go");Wait();
            Check(rows[0].Item.Done && Media.Read(t.FFprobe,rows[0].Item.Destination,null).VideoCodec=="HEVC","H.265");
            Choose("va",Plan.Mute);Choose("ve",Plan.Copy);Click("go");Wait();
            Check(rows[0].Item.Done && Media.Read(t.FFprobe,rows[0].Item.Destination,null).Audio<0,"mute");
            Click("navAudio");Choose("ab","128");
            foreach(string fmt in Plan.AudioFormats) {
                Choose("af",fmt);Click("go");Wait();
                if(!rows[0].Item.Done)Console.WriteLine(rows[0].Item.Error);
                Check(rows[0].Item.Done && Media.Read(t.FFprobe,rows[0].Item.Destination,null).Audio>=0,"audio "+fmt);
            }
            Click("clear");win.AddPaths(new[]{target});Wait();
            Check(rows.Count>10 && rows.All(r=>r.Item.Probed && r.Item.Data!=null),"folder import");
            Shot(win,"many");Click("clear");Click("navVideo");Choose("vf","MP4");
            win.Close();
            UI.Zoom=1.5f;win=new MainWindow(new string[0]);win.Opacity=0;win.ShowInTaskbar=false;win.Show();Wait();Shot(win,"large");win.Close();
            Console.WriteLine("PASS");return 0;
        }catch(Exception ex){Console.WriteLine(ex);return 1;}
    }
}
}
