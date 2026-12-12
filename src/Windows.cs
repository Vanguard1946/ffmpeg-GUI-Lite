using System;
using System.Linq;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Threading.Tasks;
using System.Collections.Generic;


[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: System.Reflection.AssemblyTitle("ffmpeg GUI-Lite")]
[assembly: System.Reflection.AssemblyVersion("1.1.0.0")]
namespace LightConvert {
class SettingsWindow:Form {
    TextBox ff,fp,log;
    ActionButton save,check;
    public Tools Result;
    public string FF {get{return ff.Text.Trim().Trim('"');}}
    public string FP {get{return fp.Text.Trim().Trim('"');}}
    public SettingsWindow(Preferences prefs,Tools tools) {
        AutoScaleMode=AutoScaleMode.None;Text="工具路径设置";BackColor=Color.White;Font=UI.Font(14);
        ClientSize=UI.Box(0,0,630,482).Size;StartPosition=FormStartPosition.CenterParent;
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;ShowInTaskbar=false;
        UI.Label(this,"FFmpeg 路径",24,18,380,32,19,true);
        UI.Label(this,"可选择程序文件或粘贴所在文件夹的完整路径。留空时自动查找。",24,55,582,26,13,false,UI.Muted);
        ff=PathField("FFmpeg",91,prefs.FFmpeg,"ffmpeg.exe");
        fp=PathField("ffprobe",169,prefs.FFprobe,"ffprobe.exe");
        UI.Label(this,"ffprobe 留空时，优先使用所选 FFmpeg 同目录下的 ffprobe.exe。",24,240,585,26,13,false,UI.Muted);
        log=new TextBox{Bounds=UI.Box(25,277,579,101),Multiline=true,ReadOnly=true,BackColor=UI.Bg,BorderStyle=BorderStyle.None,ScrollBars=ScrollBars.Vertical,Font=UI.Font(13),ForeColor=UI.Ink};
        Controls.Add(log);log.Text=tools==null?"点击「检测路径」确认两个程序可用。":Describe(tools);
        UI.Button(this,"恢复自动查找",22,409,120,40,delegate{ff.Clear();fp.Clear();log.Text="将按 bin 文件夹、程序目录、系统 PATH 的顺序查找。";},"",3);
        check=UI.Button(this,"检测路径",370,409,110,40,delegate{ValidateTools(false);});
        save=UI.Button(this,"保存",492,409,114,40,delegate{ValidateTools(true);},"",1);
        AcceptButton=save;
    }
    TextBox PathField(string label,int y,string value,string filename) {
        UI.Label(this,label,23,y,430,26,14,true);
        var box=new TextBox{Bounds=UI.Box(25,y+31,487,28),Font=UI.Font(15),Text=value};
        Controls.Add(box);
        UI.Button(this,"浏览…",521,y+26,84,36,delegate{
            using(var dlg=new OpenFileDialog{Title="选择 "+filename,Filter=filename+"|"+filename+"|应用程序|*.exe"}) {
                if(dlg.ShowDialog(this)==DialogResult.OK)box.Text=dlg.FileName;
            }
        });
        box.TextChanged+=delegate{if(log!=null)log.Text="路径已更改，保存时会重新检测。";};return box;
    }
    static string Describe(Tools t) {return "FFmpeg  "+t.Version+"\r\n"+t.FFmpeg+"\r\nffprobe  "+t.ProbeVersion+"\r\n"+t.FFprobe;}
    async void ValidateTools(bool close) {
        string a=FF,b=FP; foreach(Control c in Controls)if(c!=log)c.Enabled=false;
        log.Text="正在验证两个程序…";
        try{
            var res=await Task.Run(()=>Tools.Detect(a,b));
            if(IsDisposed)return;
            log.Text=Describe(res); log.ForeColor=UI.Green;
            if(close){Result=res;DialogResult=DialogResult.OK;Close();}
        }catch(Exception ex){if(!IsDisposed){log.Text=ex.Message;log.ForeColor=UI.Red;}}
        finally{if(!IsDisposed)foreach(Control c in Controls)c.Enabled=true;}
    }
}
partial class MainWindow:Form {
    Preferences prefs; Tools tools; string detectionError="",configError="";
    Panel sidebar,footer,paramsArea,rows,videoPanel,audioPanel,infoPanel;
    Sheet list,options;
    Label title,caption,count,footStatus,toolStatus,toolVersion,optionsHeader,infoName,videoHint,audioHint;
    ActionButton navVideo,navAudio,navInfo,settings,add,addFolder,clear,go,browse,reset,view,copyInfo;
    TextBox output,details,bitrate;
    ComboBox vf,ve,vq,vh,vr,va,vab,af,ab,ar,ac;
    DropZone empty;
    ToolTip tip=new ToolTip{AutoPopDelay=12000,InitialDelay=350,ReshowDelay=150};
    readonly List<FileRow> files=new List<FileRow>();
    FileRow selected;
    Stopper batchStop,probeStop;
    bool busy,probing,detecting,closeAfter,ready,loading;
    int mode,probeGeneration;
    string[] initial;
    public MainWindow(string[] paths) {
        initial=paths;
        try {prefs=Preferences.Read(Preferences.FileName);} catch(Exception ex){prefs=new Preferences();configError="配置读取失败，已恢复默认参数。\r\n"+ex.Message;}
        AutoScaleMode=AutoScaleMode.None;BackColor=UI.Bg;ForeColor=UI.Ink;Font=UI.Font(14);
        Text="ffmpeg GUI-Lite  1.1"; Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition=FormStartPosition.CenterScreen;DoubleBuffered=true;KeyPreview=true;
        var area=Screen.PrimaryScreen.WorkingArea;
        UI.Zoom=Math.Min(UI.Zoom,Math.Min((area.Width-24)/940f,(area.Height-60)/590f));
        MinimumSize=new Size(UI.D(932),UI.D(575));ClientSize=new Size(Math.Min(UI.D(1140),area.Width-24),Math.Min(UI.D(730),area.Height-60));
        Build();ready=true;Switch(0);Place();
        SizeChanged+=delegate{if(ready)Place();};
        Shown+=delegate{Startup();};
        FormClosing+=ClosingApp;
        KeyDown+=delegate(object s,KeyEventArgs e){
            if(e.Control && e.KeyCode==Keys.O && !busy){e.SuppressKeyPress=true;ChooseFiles();}
            if(e.KeyCode==Keys.Escape && busy)batchStop.Stop();
        };
        AllowDrop=true;DragEnter+=DragOverApp;DragDrop+=DropFiles;DragLeave+=delegate{empty.Hot=false;empty.Invalidate();};
    }
    Panel NewPanel(Control parent,Color bg) {
        var p=new Panel{BackColor=bg};parent.Controls.Add(p);return p;
    }
    void Build() {
        sidebar=NewPanel(this,Color.White);
        sidebar.Paint+=delegate(object o,PaintEventArgs e){UI.Logo(e.Graphics,UI.Box(20,26,38,38));};
        UI.Label(sidebar,"ffmpeg",65,18,95,30,19,true);
        UI.Label(sidebar,"GUI-Lite",66,46,95,22,13,true,UI.Blue);
        UI.Label(sidebar,"工具",21,99,110,23,12,true,UI.Muted);
        navVideo=UI.Button(sidebar,"视频转换",10,130,143,46,delegate{Switch(0); },"\uE8B2",2);
        navAudio=UI.Button(sidebar,"音频转换",10,182,143,46,delegate{Switch(1); },"\uE8D6",2);
        navInfo=UI.Button(sidebar,"媒体信息",10,286,143,46,delegate{Switch(2); },"\uE946",2);
        settings=UI.Button(sidebar,"路径设置",10,0,143,46,Settings,"\uE713",2);
        toolStatus=UI.Label(sidebar,"正在检测工具",21,0,140,23,13,true,UI.Muted);
        toolVersion=UI.Label(sidebar,"FFmpeg",21,0,137,24,12,false,UI.Muted);
        title=UI.Label(this,"视频转换",186,18,186,36,23,true);
        caption=UI.Label(this,"",187,56,440,24,13,false,UI.Muted);
        add=UI.Button(this,"添加文件",0,28,120,42,ChooseFiles,"\uE710",1);
        addFolder=UI.Button(this,"添加文件夹",0,28,130,42,ChooseFolder,"\uE838");
        list=new Sheet();Controls.Add(list);
        count=UI.Label(list,"文件列表",16,10,250,30,15,true);
        clear=UI.Button(list,"清空",0,7,64,33,delegate{files.Clear();RefreshFiles();},"",3);
        empty=new DropZone();list.Controls.Add(empty);empty.Click+=delegate{ChooseFiles();};
        rows=NewPanel(list,Color.White);rows.AutoScroll=true;rows.SizeChanged+=delegate{SizeRows();};
        options=new Sheet();Controls.Add(options);
        optionsHeader=UI.Label(options,"输出参数",18,10,245,30,16,true);
        paramsArea=NewPanel(options,Color.White);paramsArea.AutoScroll=true;
        videoPanel=NewPanel(paramsArea,Color.White);audioPanel=NewPanel(paramsArea,Color.White);
        infoPanel=NewPanel(options,Color.White);
        infoName=UI.Label(infoPanel,"",2,0,255,29,14,true);
        details=new TextBox{ReadOnly=true,Multiline=true,BorderStyle=BorderStyle.None,BackColor=Color.White,ForeColor=UI.Ink,Font=UI.Font(14),ScrollBars=ScrollBars.Vertical};
        infoPanel.Controls.Add(details);
        copyInfo=UI.Button(infoPanel,"复制媒体信息",0,0,258,38,delegate{try{Clipboard.SetText(details.Text);footStatus.Text="已复制媒体信息";copyInfo.Text="已复制";copyInfo.Invalidate();}catch(Exception ex){Alert(ex.Message);}},"\uE8C8");
        BuildParameters();BuildMerge();
        footer=NewPanel(this,Color.White);
        UI.Label(footer,"输出目录",20,13,78,31,14,true);
        output=new TextBox{Font=UI.Font(14),Bounds=UI.Box(102,16,340,26),Text=prefs.Output};
        footer.Controls.Add(output);
        browse=UI.Button(footer,"浏览…",0,10,78,36,ChooseOutput);
        reset=UI.Button(footer,"同源目录",0,10,86,36,delegate{output.Clear();UpdateOutput();},"",3);
        view=UI.Button(footer,"打开目录",0,10,104,36,OpenOutput,"\uE838");
        footStatus=UI.Label(footer,"",18,53,610,26,13,false,UI.Muted);
        go=UI.Button(footer,"开始转换",0,19,155,52,StartOrStop,"\uE768",1);
        tip.SetToolTip(go,"按当前设置依次转换列表内的文件，已存在的文件会自动避让。");
        tip.SetToolTip(output,"留空时输出到各自的源文件夹。也可以在此粘贴完整路径。");
        output.TextChanged+=delegate{UpdateOutput();};UpdateOutput();
        tip.SetToolTip(add,"快捷键 Ctrl + O");tip.SetToolTip(addFolder,"添加此文件夹内的常见媒体文件，不含子文件夹。");
    }
    [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,string l);
    void UpdateOutput() {SendMessage(output.Handle,0x1501,new IntPtr(1),"与源文件相同（合并时跟随第一段）");}
    ComboBox Field(Panel p,string label,int y,string[] values,string value) {
        UI.Label(p,label,0,y,88,31,14,false,UI.Muted);
        var c=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Standard,Font=UI.Font(15),Bounds=UI.Box(94,y+2,166,30),MaxDropDownItems=10,IntegralHeight=true};
        p.Controls.Add(c);Fill(c,values,value);
        c.MouseWheel+=delegate(object sender,MouseEventArgs e){if(!c.DroppedDown)((HandledMouseEventArgs)e).Handled=true;};
        return c;
    }
    void Fill(ComboBox c,string[] items,string value) {
        c.BeginUpdate();c.Items.Clear();c.Items.AddRange(items);c.SelectedIndex=Math.Max(0,Array.IndexOf(items,value));c.EndUpdate();
    }
    void BuildParameters() {
        loading=true;
        videoPanel.Size=UI.Box(0,0,265,445).Size;audioPanel.Size=UI.Box(0,0,265,320).Size;
        string[] rates={"128","160","192","256","320","96","64"};
        vf=Field(videoPanel,"输出格式",0,Plan.VideoFormats,prefs.Video);
        ve=Field(videoPanel,"视频编码",43,Plan.VideoEncoders(vf.Text),prefs.VideoEncoder);
        vq=Field(videoPanel,"画质模式",86,new[]{"均衡","高质量","小体积",Plan.Target},prefs.Quality);
        UI.Label(videoPanel,"视频码率",0,129,88,31,14,false,UI.Muted);
        bitrate=new TextBox{Bounds=UI.Box(94,131,112,30),Font=UI.Font(15),Text=prefs.Bitrate,MaxLength=6};
        videoPanel.Controls.Add(bitrate);UI.Label(videoPanel,"kbps",212,129,52,31,13,false,UI.Muted);
        tip.SetToolTip(bitrate,"画质模式选择「指定码率」后可输入目标平均码率，单位为 kbps。");
        vh=Field(videoPanel,"分辨率",172,new[]{Plan.Keep,"2160p","1440p","1080p","720p","480p","360p"},prefs.Height);
        vr=Field(videoPanel,"帧率",215,new[]{Plan.Keep,"23.976","24","25","29.97","30","50","59.94","60","120"},prefs.FrameRate);
        va=Field(videoPanel,"音频编码",258,Plan.AudioEncoders(vf.Text),prefs.VideoAudio);
        vab=Field(videoPanel,"音频码率",301,rates.Select(x=>x+" kbps").ToArray(),prefs.VideoAudioRate+" kbps");
        videoHint=UI.Label(videoPanel,"",0,345,261,83,13,false,UI.Muted);
        af=Field(audioPanel,"输出格式",0,Plan.AudioFormats,prefs.Audio);
        ab=Field(audioPanel,"码率 kbps",47,rates,prefs.AudioRate);
        ar=Field(audioPanel,"采样率 Hz",94,new[]{Plan.Keep,"48000","44100","32000","24000","22050","16000"},prefs.SampleRate);
        ac=Field(audioPanel,"声道",141,new[]{Plan.Keep,"立体声","单声道"},prefs.Channels);
        audioHint=UI.Label(audioPanel,"",0,190,261,97,13,false,UI.Muted);
        vf.SelectedIndexChanged+=delegate{
            if(loading)return;loading=true;
            Fill(ve,Plan.VideoEncoders(vf.Text),"");Fill(va,Plan.AudioEncoders(vf.Text),"");loading=false;UpdateParams();
        };
        foreach(var cb in new[]{ve,vq,va,af})cb.SelectedIndexChanged+=delegate{if(!loading)UpdateParams();};
        loading=false;UpdateParams();
    }
    void UpdateParams() {
        vq.Enabled=vh.Enabled=vr.Enabled=ve.Text!=Plan.Copy;
        bitrate.Enabled=vq.Enabled && vq.Text==Plan.Target;
        if(!bitrate.Enabled) {
            int previous;
            if(int.TryParse(bitrate.Text,out previous))bitrate.Tag=bitrate.Text;
            bitrate.Text=ve.Text==Plan.Copy?"原始":"自动";
        } else if(bitrate.Text=="自动" || bitrate.Text=="原始")bitrate.Text=bitrate.Tag as string??"2500";
        vab.Enabled=Plan.HasRate(va.Text);ab.Enabled=Plan.HasRate(Plan.AudioCodec(af.Text));ar.Enabled=af.Text!="Opus";
        tip.SetToolTip(vab,"音频码率，单位为 kbps。");
        videoHint.Text=(ve.Text==Plan.Copy?"直接复制不重编码视频，目标格式需兼容原编码。":vq.Text==Plan.Target?"目标为平均码率，实际值会有浮动。":"改码率请在画质模式选「指定码率」。")+"\r\n仅取首个视频和首条音轨，不保留字幕。";
        audioHint.Text="可直接从视频提取首条音轨。\r\n"+(ab.Enabled?"码率越高，通常文件越大。":"此格式无需设置有损压缩码率。")+(af.Text=="Opus"?"\r\nOpus 使用自动采样率。":"");
    }

    void Place(){
        SuspendLayout();
        int w=(int)Math.Round(ClientSize.Width/UI.Zoom),h=(int)Math.Round(ClientSize.Height/UI.Zoom);
        int left=188,right=w-328,lw=right-left-18,body=h-(mode==2?119:212);
        sidebar.Bounds=UI.Box(0,0,164,h);toolStatus.Top=UI.D(h-72);toolVersion.Top=UI.D(h-49);settings.Top=UI.D(h-132);
        add.Left=UI.D(w-144);addFolder.Left=UI.D(w-285);
        caption.Width=UI.D(w-482);
        list.Bounds=UI.Box(left,96,lw,body);clear.Left=UI.D(lw-74);up.Left=UI.D(lw-232);down.Left=UI.D(lw-154);count.Width=UI.D(lw-253);
        rows.SuspendLayout();rows.Bounds=UI.Box(11,51,lw-22,body-57);SizeRows();rows.ResumeLayout(true);empty.Bounds=UI.Box(1,34,lw-2,body-36);
        options.Bounds=UI.Box(right,96,304,body);
        paramsArea.Bounds=UI.Box(17,56,284,body-62);
        infoPanel.Bounds=UI.Box(16,48,277,body-62);
        details.Bounds=UI.Box(3,36,270,body-151);copyInfo.Top=UI.D(body-103);
        footer.Bounds=UI.Box(164,h-96,w-164,96);
        output.Width=UI.D(w-765);browse.Left=UI.D(w-653);reset.Left=UI.D(w-569);view.Left=UI.D(w-479);
        go.Left=UI.D(w-344);footStatus.Width=UI.D(w-385);
        SizeRows();ResumeLayout();
    }
    void Switch(int next) {
        if(busy)return;
        mode=next;navVideo.Active=next==0;navAudio.Active=next==1;navInfo.Active=next==2;navMerge.Active=next==3;
        foreach(var b in new[]{navVideo,navAudio,navInfo,navMerge})b.Invalidate();
        title.Text=new[]{"视频转换","音频转换","媒体信息","视频合并"}[mode];
        caption.Text=new[]{"选择输出格式和画质，批量转换视频。","转换音频格式，或从视频中提取音轨。","选择列表中的文件，查看视频、音频和字幕信息。","按列表从上到下合并，选中片段后可上移或下移。"}[mode];
        optionsHeader.Text=mode==2?"媒体详情":mode==3?"合并设置":"输出参数";
        mergePanel.Visible=mode==3;up.Visible=down.Visible=mode==3;
        videoPanel.Visible=mode==0;audioPanel.Visible=mode==1;
        paramsArea.Visible=mode!=2;infoPanel.Visible=mode==2;
        paramsArea.AutoScrollPosition=Point.Empty;
        footer.Visible=mode!=2;
        if(mode!=3){
            foreach(var row in files)if(row.Position!=0){row.Position=0;row.Invalidate();}
            tip.SetToolTip(go,"按当前设置依次转换列表内的文件，已存在的文件会自动避让。");
        }
        ShowDetails();UpdateState();Place();
    }
    async void Startup() {
        if(configError!="") Alert(configError);
        detecting=true;UpdateState();
        try {tools=await Task.Run(()=>Tools.Detect(prefs.FFmpeg,prefs.FFprobe));}
        catch(Exception ex){detectionError=ex.Message;}
        if(IsDisposed)return;
        detecting=false;UpdateState();
        if(initial.Length>0) AddPaths(initial);
        ProbeAll();
    }
    void Settings() {
        if(busy||detecting)return;
        using(var dialog=new SettingsWindow(prefs,tools)) {
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            prefs.FFmpeg=dialog.FF;prefs.FFprobe=dialog.FP;tools=dialog.Result;
            SaveConfig();probeGeneration++;if(probeStop!=null)probeStop.Stop();
            foreach(var f in files){f.Item=new Entry{Path=f.Item.Path};f.Invalidate();}
            UpdateState();ProbeAll();
        }
    }
    void SaveConfig() {
        prefs.Video=vf.Text;prefs.VideoEncoder=ve.Text;prefs.Quality=vq.Text;prefs.Height=vh.Text;prefs.FrameRate=vr.Text;
        prefs.VideoAudio=va.Text;prefs.VideoAudioRate=vab.Text.Split(' ')[0];prefs.Bitrate=bitrate.Enabled?bitrate.Text:(bitrate.Tag as string??"2500");
        prefs.Audio=af.Text;prefs.AudioRate=ab.Text;prefs.SampleRate=ar.Text;prefs.Channels=ac.Text;
        prefs.Output=output.Text.Trim().Trim('"');
        try{prefs.Save(Preferences.FileName);configError="";}
        catch(Exception ex){if(configError!=ex.Message)Alert("无法在程序目录保存设置，当前设置仅本次有效。请将程序放在可写文件夹。\r\n"+ex.Message);configError=ex.Message;}
    }
    void UpdateState() {
        if(!ready)return;
        count.Text="文件列表   "+files.Count;
        empty.Visible=files.Count==0;rows.Visible=files.Count>0;
        foreach(var c in new Control[]{clear,add,addFolder,navAudio,navVideo,navInfo,navMerge,paramsArea,output,browse,reset})c.Enabled=!busy;
        settings.Enabled=!busy && !detecting;clear.Enabled=!busy && files.Count>0;
        toolStatus.Text=detecting?"正在检测…":tools==null?"请设置路径":"●  工具已就绪";
        toolStatus.ForeColor=tools==null?UI.Red:UI.Green;
        toolVersion.Text=tools==null?"FFmpeg / ffprobe":"FFmpeg  "+tools.Version;
        tip.SetToolTip(toolVersion,tools==null?detectionError:tools.FFmpeg+"\r\n"+tools.FFprobe);
        go.Glyph=busy?"\uE71A":"\uE768";go.Text=mode==3?(busy?"停止合并":"开始合并"):(busy?"停止转换":"开始转换");
        go.Enabled=busy||(!detecting && !probing && files.Count>0 && tools!=null);
        go.Invalidate();
        if(!busy) footStatus.Text=tools==null?(detecting?"正在检测 FFmpeg 和 ffprobe…":"工具未就绪，请点击左侧「路径设置」。"):
            probing?"正在读取媒体信息…":files.Count==0?"添加文件后即可开始，原文件会保留。":"共 "+files.Count+" 个文件   ·   同名文件自动添加序号   ·   双击条目查看详情";
        RefreshMerge();
    }
    void ChooseFiles() {
        if(busy)return;
        using(var dialog=new OpenFileDialog{Multiselect=true,Title="添加视频或音频",Filter="媒体文件|"+string.Join(";",extensions.Select(x=>"*"+x))+"|所有文件|*.*"}) {
            if(dialog.ShowDialog(this)==DialogResult.OK)AddPaths(dialog.FileNames);
        }
    }
    static readonly string[] extensions=".mp4 .mov .mkv .wmv .webm .avi .flv .ts .mts .m2ts .mpeg .mpg .m4v .3gp .vob .ogv .mxf .rmvb .mp3 .aac .flac .wav .m4a .wma .aiff .ogg .opus .amr .ape .ac3 .alac .m4b .aif .caf .mka .weba".Split(' ');
    void ChooseFolder(){
        using(var f=new FolderBrowserDialog{Description="选择文件夹（仅添加当前层的常见音视频文件）",ShowNewFolderButton=false})if(f.ShowDialog(this)==DialogResult.OK)AddPaths(new[]{f.SelectedPath});
    }
    void ChooseOutput() {
        using(var f=new FolderBrowserDialog{Description="选择输出文件夹"}){
            if(Directory.Exists(output.Text))f.SelectedPath=output.Text;
            if(f.ShowDialog(this)==DialogResult.OK)output.Text=f.SelectedPath;
        }
    }
    void OpenOutput(){
        string path=output.Text.Trim().Trim('"');
        if(path=="" && mode==3 && files.Count>0)path=Path.GetDirectoryName(files[0].Item.Path);
        if(path=="" && selected!=null)path=Path.GetDirectoryName(selected.Item.Path);
        if(!Directory.Exists(path)){Alert("请选择文件或已有的输出文件夹。");return;}
        try {Process.Start("explorer.exe",Runner.Quote(Path.GetFullPath(path)));}catch(Exception ex){Alert(ex.Message);}
    }
    void DragOverApp(object s,DragEventArgs e){
        if(!busy && e.Data.GetDataPresent(DataFormats.FileDrop)){e.Effect=DragDropEffects.Copy;empty.Hot=true;empty.Invalidate();}
    }
    void DropFiles(object s,DragEventArgs e){
        empty.Hot=false;empty.Invalidate();
        if(!busy && e.Data.GetDataPresent(DataFormats.FileDrop))AddPaths((string[])e.Data.GetData(DataFormats.FileDrop));
    }
    public void AddPaths(IEnumerable<string> input) {
        if(busy)return;
        int old=files.Count;
        var seen=new HashSet<string>(files.Select(r=>r.Item.Path),StringComparer.OrdinalIgnoreCase);
        try {
            foreach(string raw in input) {
                var paths=Directory.Exists(raw)?Directory.EnumerateFiles(raw).Where(x=>extensions.Contains(Path.GetExtension(x),StringComparer.OrdinalIgnoreCase)).OrderBy(x=>x):new[]{raw}.AsEnumerable();
                foreach(var path in paths) {
                    string full=Path.GetFullPath(path);
                    if(!File.Exists(full)|| !seen.Add(full))continue;
                    var row=new FileRow(new Entry{Path=full});
                    row.Pick=delegate{SelectFile(row);};
                    row.Remove=delegate{files.Remove(row);RefreshFiles();};
                    row.Open=delegate{OpenRow(row);};
                    tip.SetToolTip(row,full);files.Add(row);
                }
            }
        }catch(Exception ex){Alert(ex.Message);}
        if(files.Count==old){footStatus.Text="没有可添加的新文件，重复文件会自动跳过。";return;}
        RefreshFiles();ProbeAll();
    }
    void OpenRow(FileRow row) {
        var item=row.Item;
        if(item.Error!="")Alert(item.Error);
        else if(item.Done && File.Exists(item.Destination)) {
            try{Process.Start("explorer.exe","/select,"+Runner.Quote(item.Destination));}catch(Exception ex){Alert(ex.Message);}
        } else if(item.Data!=null && !busy){SelectFile(row);Switch(2);}
    }
    void SelectFile(FileRow row){
        if(selected!=null){selected.Active=false;selected.Invalidate();}
        selected=row;
        if(row!=null){row.Active=true;row.Invalidate();}
        ShowDetails();RefreshMerge();
    }
    void ShowDetails(){
        var item=selected==null?null:selected.Item;
        infoName.Text=item==null?"尚未选择文件":"源文件信息";
        details.Text=item==null?"添加文件后点击列表中的条目。":item.Data!=null?item.Data.Details:item.Error!=""?item.Error:tools==null?"请先设置 FFmpeg 路径。":"正在读取…";
        copyInfo.Text="复制媒体信息";copyInfo.Invalidate();copyInfo.Enabled=item!=null && item.Data!=null;
    }
    void RefreshFiles(){
        rows.SuspendLayout();
        foreach(var row in rows.Controls.OfType<FileRow>().Where(r=>!files.Contains(r)).ToArray()){tip.SetToolTip(row,null);rows.Controls.Remove(row);row.Dispose();}
        rows.AutoScrollPosition=Point.Empty;
        for(int i=0;i<files.Count;i++) {
            var row=files[i];row.Top=i*UI.D(87);if(row.Parent==null)rows.Controls.Add(row);
        }
        rows.ResumeLayout();SizeRows();
        if(selected==null || !files.Contains(selected))SelectFile(files.FirstOrDefault());
        if(probeStop!=null && !files.Any(x=>!x.Item.Probed)){probeGeneration++;probeStop.Stop();}
        UpdateState();
    }
    void SizeRows(){
        int width=rows.ClientSize.Width-(files.Count*UI.D(87)>rows.Height && !rows.VerticalScroll.Visible?SystemInformation.VerticalScrollBarWidth+3:3);
        foreach(var row in files)row.Width=Math.Max(1,width);
    }
    async void ProbeAll(){
        if(probing || tools==null || busy || !files.Any(x=>!x.Item.Probed))return;
        probing=true;UpdateState();
        try{
            while(!IsDisposed){
                var row=files.FirstOrDefault(x=>!x.Item.Probed);
                if(row==null)break;
                var entry=row.Item;entry.Status="读取中";row.Invalidate();
                var generation=probeGeneration;var probe=tools.FFprobe;var stop=probeStop=new Stopper();
                try {
                    var data=await Task.Run(()=>Media.Read(probe,entry.Path,stop));
                    entry.Data=data;entry.Status="就绪";
                }catch(Exception ex){entry.Error=ex.Message;entry.Status="读取失败";}
                if(IsDisposed)return;
                if(generation!=probeGeneration || row.IsDisposed)continue;
                entry.Probed=true;row.Invalidate();if(row==selected)ShowDetails();
            }
        }finally{probing=false;probeStop=null;if(!IsDisposed)UpdateState();}
    }

    Plan GetPlan(){
        string dir=output.Text.Trim().Trim('"');
        if(dir!="" && (!Path.IsPathRooted(dir) || (dir.Length>1 && dir[1]==':' && (dir.Length<3 || (dir[2]!='\\' && dir[2]!='/'))) || File.Exists(dir)))throw new Exception("请填写完整的输出文件夹路径，或留空使用源文件目录。");
        if(dir!="")dir=Path.GetFullPath(dir);
        int rate;
        if((!int.TryParse(bitrate.Text,out rate)||rate<10||rate>999999) && mode==0 && bitrate.Enabled)throw new Exception("视频码率需为 10 至 999999 之间的整数，单位 kbps。");
        return new Plan{OnlyAudio=mode==1,Format=mode==1?af.Text:vf.Text,Encoder=ve.Text,Quality=vq.Text,Height=vh.Text,FrameRate=vr.Text,Bitrate=rate,Sound=mode==1?Plan.AudioCodec(af.Text):va.Text,AudioRate=mode==1?ab.Text:vab.Text.Split(' ')[0],SampleRate=ar.Text,Channels=ac.Text,DirectoryPath=dir};
    }
    async void StartOrStop(){
        if(busy){batchStop.Stop();footStatus.Text="正在停止…";go.Enabled=false;return;}
        if(probing || files.Count==0 || tools==null || mode==2)return;
        Plan plan;try {plan=GetPlan();}catch(Exception ex){Alert(ex.Message);return;}
        if(mode==3){await StartMerge(plan.DirectoryPath);return;}
        SaveConfig();busy=true;batchStop=new Stopper();
        int good=0,failed=0;
        foreach(var f in files) {
            var i=f.Item;
            if(i.Data!=null){tip.SetToolTip(f,i.Path);i.Done=false;i.Error="";i.Status="等待中";i.Percent=0;i.Destination="";}
            f.Locked=true;f.Invalidate();
        }
        UpdateState();
        try{
            for(int n=0;n<files.Count;n++){
                if(batchStop.Cancelled)break;
                var row=files[n];var item=row.Item;
                if(item.Data==null){failed++;continue;}
                rows.ScrollControlIntoView(row);SelectFile(row);
                item.Status="转换中";row.Invalidate();
                string prefix=string.Format("正在转换   {0} / {1}   ·   ",n+1,files.Count);
                footStatus.Text=prefix+Path.GetFileName(item.Path);
                try {
                    var progress=new Progress<int>(delegate(int percent){
                        if(item.Status!="转换中" || row.IsDisposed || !busy)return;
                        item.Percent=percent;row.Invalidate();footStatus.Text=prefix+percent+"%   ·   "+Path.GetFileName(item.Path);
                    });
                    item.Destination=await Task.Run(()=>plan.ConvertFile(tools,item.Path,item.Data,((IProgress<int>)progress).Report,batchStop));
                    item.Status="已完成";item.Done=true;good++;tip.SetToolTip(row,"点击「已完成」定位文件\r\n"+item.Destination);
                }catch(OperationCanceledException){item.Status="已停止";}
                catch(Exception ex){item.Status="转换失败";item.Error="未转换 "+Path.GetFileName(item.Path)+"\r\n"+(plan.Encoder==Plan.Copy || plan.Sound==Plan.Copy?"若目标格式不兼容，请改用重新编码。\r\n":"")+ex.Message;failed++;tip.SetToolTip(row,"点击「转换失败」查看原因");}
                row.Invalidate();
            }
        } finally {
            foreach(var f in files){if(f.Item.Status=="等待中")f.Item.Status="就绪";f.Locked=false;f.Invalidate();}
            busy=false;UpdateState();
            footStatus.Text=(batchStop.Cancelled?"已停止":"转换结束")+"   ·   成功 "+good+"   ·   失败 "+failed+"   ·   点击文件状态查看结果";
            if(closeAfter)Close();
        }
    }
    void ClosingApp(object sender,FormClosingEventArgs e){
        if(busy){
            e.Cancel=true;
            if(MessageBox.Show(this,"停止当前任务并退出？已完成的文件会保留。","ffmpeg GUI-Lite",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes){closeAfter=true;batchStop.Stop();}
            return;
        }
        if(probeStop!=null)probeStop.Stop();
        SaveConfig();tip.Dispose();
    }
    void Alert(string text){MessageBox.Show(this,text,"ffmpeg GUI-Lite",MessageBoxButtons.OK,MessageBoxIcon.Information);}
}
static class Program {
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [STAThread] public static void Main(string[] args){
        SetProcessDPIAware();
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        using(var g=Graphics.FromHwnd(IntPtr.Zero))UI.Zoom=g.DpiX/96f;
        Application.Run(new MainWindow(args));
    }
}
}
