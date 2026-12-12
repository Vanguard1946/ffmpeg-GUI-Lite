using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Xml.Serialization;

namespace LightConvert {
public class Preferences {
    public string FFmpeg="", FFprobe="", Output="";
    public string Video="MP4", Audio="MP3";
    public string VideoEncoder="", Quality="", FrameRate="", Height="", VideoAudio="", VideoAudioRate="", Bitrate="2500";
    public string AudioRate="192", SampleRate="", Channels="";
    public static string FileName { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"settings.xml"); } }
    public static Preferences Read(string path) {
        if(!File.Exists(path)) return new Preferences();
        using(var s = File.OpenRead(path)) return (Preferences)new XmlSerializer(typeof(Preferences)).Deserialize(s);
    }
    public void Save(string path) {
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using(var s = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write)) new XmlSerializer(typeof(Preferences)).Serialize(s,this);
            if (File.Exists(path)) File.Replace(tmp,path,null);
            else File.Move(tmp,path);
        } finally { if(File.Exists(tmp)) File.Delete(tmp); }
    }
}
class Tools {
    public string FFmpeg, FFprobe, Version, ProbeVersion;
    public static string Resolve(string name, string custom, string sibling) {
        if(!string.IsNullOrWhiteSpace(custom)) {
            string path=custom.Trim().Trim('"');
            if(Directory.Exists(path)) path=Path.Combine(path,name);
            if(!Path.IsPathRooted(path) || !File.Exists(path)) throw new Exception("找不到 "+name+"，请在设置中检查路径。\r\n"+path);
            return Path.GetFullPath(path);
        }
        string root=AppDomain.CurrentDomain.BaseDirectory;
        var dirs=new List<string>{sibling,Path.Combine(root,"bin"),root};
        dirs.AddRange((Environment.GetEnvironmentVariable("PATH")??"").Split(';'));
        foreach(string dir in dirs) {
            if(string.IsNullOrWhiteSpace(dir)) continue;
            try {
                var folder=dir.Trim().Trim('"');
                if(!Path.IsPathRooted(folder)) continue;
                var file=Path.Combine(folder,name);
                if(File.Exists(file)) return Path.GetFullPath(file);
            } catch(ArgumentException) {}
        }
        throw new Exception("没有找到 "+name+"。请指定文件，或将它放入软件旁的 bin 文件夹。");
    }
    public static Tools Detect(string ff,string fp) {
        var t=new Tools();
        t.FFmpeg=Resolve("ffmpeg.exe",ff,null);
        t.FFprobe=Resolve("ffprobe.exe",fp,Path.GetDirectoryName(t.FFmpeg));
        t.Version=Check(t.FFmpeg,"ffmpeg");
        t.ProbeVersion=Check(t.FFprobe,"ffprobe");
        return t;
    }
    static string Check(string file,string app) {
        string line=Runner.Run(file,new[]{"-version"},null,null,10000).Split('\n')[0].Trim();
        if(!line.StartsWith(app+" version ",StringComparison.OrdinalIgnoreCase)) throw new Exception("所选程序不是 "+app+"，请检查文件路径。");
        return line.Split(' ')[2].Split('-')[0];
    }
}
class Stopper {
    readonly object sync=new object();
    Process running;
    public volatile bool Cancelled;
    public void Bind(Process p) {lock(sync){running=p;if(Cancelled) Kill();}}
    public void Stop() {lock(sync){Cancelled=true; Kill();}}
    void Kill() {try {if(running!=null && !running.HasExited) running.Kill();} catch(InvalidOperationException){} catch(System.ComponentModel.Win32Exception){}}
}
class Runner {
    // All arguments are separate tokens. No shell or command script is involved.
    public static string Quote(string arg) {
        if(arg.Contains("\"")) throw new ArgumentException("参数中不能包含双引号。");
        return "\""+arg+new string('\\',arg.Length-arg.TrimEnd('\\').Length)+"\"";
    }
    public static string Run(string file, IEnumerable<string> args, Action<string> onLine, Stopper stopper,int timeout) {
        if(stopper!=null && stopper.Cancelled) throw new OperationCanceledException();
        var start = new ProcessStartInfo(file,string.Join(" ",args.Select(Quote))){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=Encoding.UTF8, StandardErrorEncoding=Encoding.UTF8};
        using(var p=new Process{StartInfo=start}) {
            p.Start();
            if(stopper!=null) stopper.Bind(p);
            try {
                var output=new StringBuilder();
                var errors=new StringBuilder();
                var stdout=Task.Run(delegate {
                    string line;
                    while((line=p.StandardOutput.ReadLine())!=null) {
                        if(onLine!=null) onLine(line);
                        else if(output.Length<16777216) output.AppendLine(line);
                    }
                });
                var stderr=Task.Run(delegate {
                    string line;
                    while((line=p.StandardError.ReadLine())!=null) if(errors.Length<4000) errors.AppendLine(line);
                });
                if(!p.WaitForExit(timeout)) {
                    try {p.Kill();}catch(InvalidOperationException){}
                    p.WaitForExit(); Task.WaitAll(stdout,stderr);
                    throw new Exception("程序响应超时，请检查文件和工具路径。");
                }
                Task.WaitAll(stdout,stderr);
                if(stopper!=null && stopper.Cancelled) throw new OperationCanceledException();
                if(p.ExitCode!=0) throw new Exception(errors.Length>0?errors.ToString().Trim():"进程退出码 "+p.ExitCode);
                return output.ToString();
            } finally { if(stopper!=null) stopper.Bind(null); }
        }
    }
}
class Media {
    public string Summary, Details;
    public int Video=-1,Audio=-1,AudioChannels,Width,Height;
    public double Fps,VideoDuration;
    public string Signature="";
    public double Duration;
    public string VideoCodec="",AudioCodec="";
    static string Get(Dictionary<string,object> d,string key) {
        object v;
        return d!=null && d.TryGetValue(key,out v) && v!=null && v.ToString()!="N/A"?v.ToString():"";
    }
    static double Num(string n) {
        double result; return double.TryParse(n,NumberStyles.Float,CultureInfo.InvariantCulture,out result)?result:0;
    }
    static string Rate(string n) { return Num(n)>0 ? (Num(n)/1000).ToString("0")+" kbps" : "未知"; }
    public static string Size(long bytes) {
        string[] units={"B","KB","MB","GB","TB"}; double n=bytes; int i=0;
        while(n>=1024 && i<4){n/=1024;i++;}
        return n.ToString("0.##")+" "+units[i];
    }
    public static string Time(double sec) {
        if(sec<=0 || sec>3e9) return "未知时长";
        var ts=TimeSpan.FromSeconds(sec);
        return ((int)ts.TotalHours).ToString("00")+":"+ts.Minutes.ToString("00")+":"+ts.Seconds.ToString("00");
    }
    public static Media Read(string probe,string path,Stopper stopper) {
        string json=Runner.Run(probe,new[]{"-v","error","-show_format","-show_data_hash","sha256","-show_streams","-of","json",path},null,stopper,45000);
        var root=new JavaScriptSerializer{MaxJsonLength=16777216}.Deserialize<Dictionary<string,object>>(json);
        if(!root.ContainsKey("format") || !root.ContainsKey("streams")) throw new Exception("未识别到媒体流。");
        var f=(Dictionary<string,object>)root["format"];
        var m=new Media{Duration=Num(Get(f,"duration")),Signature=Get(f,"format_name")};
        var text=new StringBuilder();
        var size=Size(new FileInfo(path).Length);
        string desc="";
        foreach(Dictionary<string,object> s in (System.Collections.IEnumerable)root["streams"]) {
            int idx=Convert.ToInt32(s["index"]);
            string type=Get(s,"codec_type"), codec=Get(s,"codec_name").ToUpperInvariant();
            var disp=s.ContainsKey("disposition")?s["disposition"] as Dictionary<string,object>:null;
            bool cover=Get(disp,"attached_pic")=="1";
            var tags=s.ContainsKey("tags")?s["tags"] as Dictionary<string,object>:null;
            var lang=Get(tags,"language");
            int rotation=(int)Num(Get(tags,"rotate"));
            if(s.ContainsKey("side_data_list")) foreach(Dictionary<string,object> d in (System.Collections.IEnumerable)s["side_data_list"])
                if(d.ContainsKey("rotation")) rotation=(int)Num(Get(d,"rotation"));
            m.Signature+="|"+rotation+"|"+cover+"|"+string.Join("/",new[]{"index","codec_type","codec_name","profile","width","height","sample_aspect_ratio","pix_fmt","color_space","r_frame_rate","time_base","sample_rate","channels","channel_layout","extradata_hash"}.Select(k=>Get(s,k)));
            string title=type=="video"?(cover?"封面":"视频"):type=="audio"?"音频":type=="subtitle"?"字幕":"其他";
            text.AppendLine("\r\n"+title+"流  #"+idx+"   "+codec+(lang!="" && lang!="und"?"  ·  "+lang:""));
            if(m.Duration<=0) m.Duration=Num(Get(s,"duration"));
            if(type=="video" && !cover) {
                var wh=Get(s,"width")+" × "+Get(s,"height");
                string[] parts=Get(s,"avg_frame_rate").Split('/');
                string fps=parts.Length==2 && Num(parts[1])>0?(Num(parts[0])/Num(parts[1])).ToString("0.###")+" fps":"未知帧率";
                if(m.Video<0) {
                    m.Video=idx;m.VideoCodec=codec;desc=wh+"  ·  "+codec;
                    int w=(int)Num(Get(s,"width")),h=(int)Num(Get(s,"height"));
                    var sar=Get(s,"sample_aspect_ratio").Split(':');
                    if(sar.Length==2 && Num(sar[1])>0 && Num(sar[0])>0)w=(int)Math.Round(w*Num(sar[0])/Num(sar[1]));
                    bool flip=Math.Abs(rotation%180)==90;
                    m.Width=flip?h:w; m.Height=flip?w:h;
                    m.VideoDuration=Num(Get(s,"duration"));
                    if(parts.Length==2 && Num(parts[1])>0)m.Fps=Num(parts[0])/Num(parts[1]);
                }
                text.AppendLine(wh+"   "+fps).AppendLine(Get(s,"pix_fmt")+"   "+Rate(Get(s,"bit_rate")));
                if(Get(s,"color_space")!="") text.AppendLine("色彩空间    "+Get(s,"color_space"));
            } else if(type=="audio") {
                if(m.Audio<0) {m.Audio=idx;m.AudioCodec=codec;m.AudioChannels=(int)Num(Get(s,"channels"));if(desc=="")desc=codec+"  ·  "+Get(s,"sample_rate")+" Hz";}
                text.AppendLine(Get(s,"sample_rate")+" Hz   "+Get(s,"channels")+" 声道   "+Rate(Get(s,"bit_rate")));
            }
        }
        if(m.Video<0 && m.Audio<0) throw new Exception("没有可以转换的音频或视频流。");
        m.Summary=desc+"  ·  "+Time(m.Duration)+"  ·  "+size;
        m.Details=Path.GetFileName(path)+"\r\n\r\n封装    "+Get(f,"format_name")+"\r\n大小    "+size+
            "\r\n时长    "+Time(m.Duration)+"\r\n总码率    "+Rate(Get(f,"bit_rate"))+"\r\n"+text+"\r\n源文件\r\n"+path;
        return m;
    }
}

class Plan {
    public bool OnlyAudio;
    public string Format, Encoder, Quality, Height, FrameRate, Sound, AudioRate, SampleRate, Channels, DirectoryPath;
    public int Bitrate;
    public static readonly string[] VideoFormats={"MP4","MKV","MOV","AVI","WebM","TS"};
    public static readonly string[] AudioFormats={"MP3","M4A","WAV","FLAC","AAC","OGG","Opus"};
    public const string Copy="直接复制", Mute="移除音频", Keep="保持原始", Target="指定码率";
    public static string[] VideoEncoders(string fmt) {
        switch(fmt) {
            case "WebM": return new[]{"VP9",Copy};
            case "AVI": return new[]{"MPEG-4","H.264",Copy};
            default: return new[]{"H.264","H.265",Copy};
        }
    }
    public static string[] AudioEncoders(string fmt) {
        switch(fmt) {
            case "WebM": return new[]{"Opus","Vorbis",Copy,Mute};
            case "AVI": return new[]{"MP3",Copy,Mute};
            case "MKV": return new[]{"AAC","MP3","Opus","FLAC",Copy,Mute};
            case "MOV": return new[]{"AAC","PCM",Copy,Mute};
            default: return new[]{"AAC","MP3",Copy,Mute};
        }
    }
    public static string AudioCodec(string fmt) {
        switch(fmt){case "M4A":return "AAC";case "OGG":return "Vorbis";case "WAV":return "PCM";default:return fmt;}
    }
    public static bool HasRate(string codec) {return codec!=Copy && codec!=Mute && codec!="PCM" && codec!="FLAC";}
    public List<string> Arguments(string source,Media m,string temp) {
        var a=new List<string>{"-hide_banner","-nostdin","-v","error","-n","-progress","pipe:1","-nostats","-i",source};
        if(OnlyAudio && m.Audio<0) throw new Exception("没有音轨，无法提取音频。");
        if(!OnlyAudio && m.Video<0) throw new Exception("没有视频轨，请切换到音频转换。");
        if(!OnlyAudio) {
            a.AddRange(new[]{"-map","0:"+m.Video,"-c:v",Encoder==Copy?"copy":Encoder=="VP9"?"libvpx-vp9":Encoder=="H.265"?"libx265":Encoder=="MPEG-4"?"mpeg4":"libx264"});
            if(Encoder!=Copy) {
                string scale=Height==Keep?"scale=trunc(iw/2)*2:trunc(ih/2)*2":"scale=-2:"+Height.Replace("p","");
                a.AddRange(new[]{"-vf",scale,"-pix_fmt","yuv420p"});
                if(FrameRate!=Keep)a.AddRange(new[]{"-r",FrameRate});
                if(Encoder=="H.264" || Encoder=="H.265")a.AddRange(new[]{"-preset","veryfast"});
                if(Encoder=="H.265" && (Format=="MP4" || Format=="MOV"))a.AddRange(new[]{"-tag:v","hvc1"});
                if(Encoder=="VP9")a.AddRange(new[]{"-cpu-used","4"});
                if(Quality==Target) a.AddRange(new[]{"-b:v",Bitrate+"k"});
                else {
                    int level=Quality=="高质量"?0:Quality=="小体积"?2:1;
                    if(Encoder=="MPEG-4") a.AddRange(new[]{"-q:v",new[]{"2","5","9"}[level]});
                    else {
                        int crf=(Encoder=="VP9"?31:Encoder=="H.265"?27:23)+(level-1)*5;
                        a.AddRange(new[]{"-crf",crf.ToString()});
                        if(Encoder=="VP9") a.AddRange(new[]{"-b:v","0"});
                    }
                }
            }
        }
        if(m.Audio>=0 && Sound!=Mute) {
            string codec=Sound==Copy?"copy":Sound=="MP3"?"libmp3lame":Sound=="Opus"?"libopus":Sound=="Vorbis"?"libvorbis":Sound=="PCM"?"pcm_s16le":Sound=="FLAC"?"flac":"aac";
            a.AddRange(new[]{"-map","0:"+m.Audio,"-c:a",codec});
            if(HasRate(Sound)) a.AddRange(new[]{"-b:a",AudioRate+"k"});
            if(OnlyAudio && SampleRate!=Keep && Sound!="Opus")a.AddRange(new[]{"-ar",SampleRate});
            if(OnlyAudio && Channels!=Keep)a.AddRange(new[]{"-ac",Channels=="单声道"?"1":"2"});
            else if(m.AudioChannels>2 && (Sound=="MP3" || Sound=="Vorbis")) a.AddRange(new[]{"-ac","2"});
        } else a.Add("-an");
        if(Format=="MP4" || Format=="MOV" || Format=="M4A") a.AddRange(new[]{"-movflags","+faststart"});
        a.Add(temp);
        return a;
    }
    public string ConvertFile(Tools tools,string source,Media m,Action<int> progress,Stopper stop) {
        return OutputFile.Write(DirectoryPath,source,Format,stop,delegate(string temp){
            OutputFile.Encode(tools,Arguments(source,m,temp),m.Duration,progress,stop);
        });
    }
}
static class OutputFile {
    public static string Name(string source,string format,int index) {
        return "输出_"+Path.GetFileNameWithoutExtension(source)+(index==0?"":" ("+index+")")+"."+format.ToLowerInvariant();
    }
    public static void Encode(Tools tools,List<string> args,double duration,Action<int> progress,Stopper stop) {
        int last=-1;
        Runner.Run(tools.FFmpeg,args,delegate(string line){
            long us;
            if(duration>0 && line.StartsWith("out_time_us=") && long.TryParse(line.Substring(12),out us)) {
                int pc=(int)Math.Min(99,Math.Max(0,us/(10000.0*duration)));
                if(pc>last){last=pc;progress(pc);}
            }
        },stop,-1);
    }
    public static string Write(string folder,string source,string format,Stopper stop,Action<string> create) {
        string dir=string.IsNullOrEmpty(folder)?Path.GetDirectoryName(source):folder;
        Directory.CreateDirectory(dir);
        string ext="."+format.ToLowerInvariant();
        string temp=Path.Combine(dir,".light-"+Guid.NewGuid().ToString("N")+ext);
        try {
            create(temp);
            if(stop.Cancelled)throw new OperationCanceledException();
            if(!File.Exists(temp) || new FileInfo(temp).Length==0) throw new Exception("没有生成有效的文件。");
            for(int i=0;i<10000;i++) {
                string dest=Path.Combine(dir,Name(source,format,i));
                if(File.Exists(dest) || Directory.Exists(dest)) continue;
                try {File.Move(temp,dest);return dest;}catch(IOException){if(!File.Exists(dest))throw;}
            }
            throw new Exception("同名文件太多，请换一个输出目录。");
        } finally { if(File.Exists(temp)) File.Delete(temp); }
    }
}
}
