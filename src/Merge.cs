using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
namespace LightConvert {
static class Merge {
    public const string Compatible="兼容合并", Fast="快速合并";
    static string Number(double n) {return n.ToString("0.######",CultureInfo.InvariantCulture);}
    static int Even(double value) {return Math.Max(2,(int)Math.Round(value/2)*2);}
    public static string Validate(Entry[] clips,bool fast) {
        if(clips.Length<2)return "请添加至少两个视频文件。";
        foreach(var clip in clips){
            if(clip.Data==null || clip.Data.Video<0)return "请移除无法读取或没有画面的文件："+Path.GetFileName(clip.Path);
            if(fast && clip.Data.Signature!=clips[0].Data.Signature)return "视频或音轨参数不同，请切换到兼容合并。";
            if(!fast && (clip.Data.Width<=0 || clip.Data.Height<=0))return "无法确定画面尺寸："+Path.GetFileName(clip.Path);
        }
        return "";
    }
    public static string Join(Tools tools,Entry[] clips,string dir,string format,bool fast,Action<int> progress,Stopper stop) {
        string warning=Validate(clips,fast);
        if(warning!="")throw new Exception(warning);
        double duration=clips.Sum(x=>x.Data.VideoDuration>0?x.Data.VideoDuration:x.Data.Duration);
        bool sound=clips.Any(x=>x.Data.Audio>=0);
        return OutputFile.Write(dir,clips[0].Path,format,stop,delegate(string temp){
            string sidecar=temp+(fast?".ffconcat":".filter");
            try {
                var args=new List<string>{"-hide_banner","-nostdin","-v","error","-n","-progress","pipe:1","-nostats"};
                if(fast) {
                    // ffconcat uses single quotes and its own escaping, independently of the process arguments.
                    var lines=clips.Select(x=>"file '"+x.Path.Replace('\\','/').Replace("'","'\\''")+"'");
                    File.WriteAllLines(sidecar,lines,new UTF8Encoding(false));
                    args.AddRange(new[]{"-f","concat","-safe","0","-protocol_whitelist","file","-i",sidecar,"-map","0:"+clips[0].Data.Video});
                    if(sound)args.AddRange(new[]{"-map","0:"+clips[0].Data.Audio});
                    args.AddRange(new[]{"-c","copy"});
                    // AAC priming at a join can overlap the preceding packet. MKV timestamps have millisecond precision.
                    if(sound && clips[0].Data.AudioCodec=="AAC")
                        args.AddRange(new[]{"-bsf:a","setts=ts='if(eq(N,0),TS,max(TS,PREV_OUTDTS+ceil(0.001/TB)))'"});
                } else {
                    args.Add("-xerror");
                    foreach(var clip in clips)args.AddRange(new[]{"-threads","2","-i",clip.Path});
                    var graph=Filter(clips,sound);
                    if(graph.Length+args.Sum(s=>s.Length+3)>30000) {
                        File.WriteAllText(sidecar,graph,new UTF8Encoding(false));
                        args.AddRange(new[]{"-/filter_complex",sidecar});
                    } else args.AddRange(new[]{"-filter_complex",graph});
                    args.AddRange(new[]{"-map","[video]","-c:v","libx264","-preset","veryfast","-crf","20","-pix_fmt","yuv420p"});
                    if(sound)args.AddRange(new[]{"-map","[audio]","-c:a","aac","-b:a","192k"});
                }
                if(format=="MP4" || format=="MOV")args.AddRange(new[]{"-movflags","+faststart"});
                args.Add(temp);
                if(args.Sum(s=>s.Length+3)>32000)throw new Exception("这些文件的完整路径合计过长，请缩短路径或分批合并。");
                OutputFile.Encode(tools,args,duration,progress,stop);
                var result=Media.Read(tools.FFprobe,temp,stop);
                if(result.Video<0 || (sound && result.Audio<0))throw new Exception("合并结果缺少画面或声音。");
                if(clips.All(x=>x.Data.Duration>0) && result.Duration>0 && result.Duration<duration-Math.Max(0.5,duration*0.02))
                    throw new Exception("合并时长明显短于素材总时长，请检查输入文件。");
            } finally {if(File.Exists(sidecar))File.Delete(sidecar);}
        });
    }
    static string Filter(Entry[] clips,bool sound) {
        var first=clips[0].Data;
        int width=Even(first.Width),height=Even(first.Height);
        string fps=Number(first.Fps>=1 && first.Fps<=240?first.Fps:30);
        var graph=new StringBuilder();
        var inputs=new StringBuilder();
        for(int i=0;i<clips.Length;i++) {
            Media m=clips[i].Data;
            double factor=Math.Min((double)width/m.Width,(double)height/m.Height);
            int w=Math.Min(width,Even(m.Width*factor)),h=Math.Min(height,Even(m.Height*factor));
            graph.Append("["+i+":"+m.Video+"]setpts=PTS-STARTPTS,scale="+w+":"+h+",setsar=1,pad="+width+":"+height+
                ":(ow-iw)/2:(oh-ih)/2:black,fps="+fps+",format=yuv420p[v"+i+"];");
            inputs.Append("[v"+i+"]");
            if(!sound)continue;
            double seconds=m.VideoDuration>0?m.VideoDuration:m.Duration;
            if(m.Audio>=0) {
                graph.Append("["+i+":"+m.Audio+"]asetpts=PTS-STARTPTS,aresample=48000,aformat=sample_fmts=fltp:channel_layouts=stereo");
                if(seconds>0)graph.Append(",apad,atrim=duration="+Number(seconds));
            } else {
                if(seconds<=0)throw new Exception("无声片段时长未知，无法补齐音轨："+Path.GetFileName(clips[i].Path));
                graph.Append("anullsrc=r=48000:cl=stereo,atrim=duration="+Number(seconds)+",aformat=sample_fmts=fltp");
            }
            graph.Append("[a"+i+"];");inputs.Append("[a"+i+"]");
        }
        graph.Append(inputs).Append("concat=n="+clips.Length+":v=1:a="+(sound?"1[video][audio]":"0[video]"));
        return graph.ToString();
    }
}
}
