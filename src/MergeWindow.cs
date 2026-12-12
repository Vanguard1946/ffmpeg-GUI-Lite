using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LightConvert {
partial class MainWindow {
    ActionButton navMerge,up,down;
    Panel mergePanel;
    Label mergeSummary,mergeHint,mergeFile;
    ComboBox mergeFormat,mergeMethod;
    void BuildMerge(){
        navMerge=UI.Button(sidebar,"视频合并",10,234,143,46,delegate{Switch(3); },"\uE8F1",2);
        up=UI.Button(list,"上移",0,7,73,34,delegate{MoveClip(-1); },"\uE74A");
        down=UI.Button(list,"下移",0,7,73,34,delegate{MoveClip(1); },"\uE74B");
        mergePanel=NewPanel(paramsArea,Color.White);
        mergePanel.Size=UI.Box(0,0,265,390).Size;
        mergeFormat=Field(mergePanel,"输出格式",0,new[]{"MP4","MKV","MOV"},"MP4");
        mergeMethod=Field(mergePanel,"合并方式",46,new[]{Merge.Compatible,Merge.Fast},Merge.Compatible);
        mergeHint=UI.Label(mergePanel,"",0,87,261,92,13,false,UI.Muted);
        UI.Label(mergePanel,"合并预览",0,195,259,27,14,true);
        mergeSummary=UI.Label(mergePanel,"",0,224,259,46,13,false,UI.Blue);
        mergeFile=UI.Label(mergePanel,"",0,270,259,32,13,true);
        UI.Label(mergePanel,"文件名取自第一段，重名时自动加序号。\r\n仅合并首个视频流和首条音轨，不含字幕。",0,313,262,65,13,false,UI.Muted);
        mergeMethod.SelectedIndexChanged+=delegate{RefreshMerge();};
        mergeFormat.SelectedIndexChanged+=delegate{RefreshMerge();};
    }
    void MoveClip(int delta) {
        int index=files.IndexOf(selected),next=index+delta;
        if(busy || index<0 || next<0 || next>=files.Count)return;
        files[index]=files[next];files[next]=selected;
        RefreshFiles();rows.ScrollControlIntoView(selected);
    }
    void RefreshMerge() {
        if(!ready)return;
        bool joining=mode==3;
        if(!joining)return;
        for(int i=0;i<files.Count;i++){
            if(files[i].Position!=i+1){files[i].Position=i+1;files[i].Invalidate();}
        }
        int index=files.IndexOf(selected);
        up.Enabled=!busy && index>0;down.Enabled=!busy && index>=0 && index<files.Count-1;
        var clips=files.Select(f=>f.Item).ToArray();
        bool fast=mergeMethod.Text==Merge.Fast;
        string warning=Merge.Validate(clips,fast);
        mergeHint.Text=fast?"直接复制音视频，不重新编码。各段的编码、尺寸、帧率和音轨等参数须一致，并与输出格式兼容。":
            "统一为 H.264，画幅和帧率跟随第一段。画面等比缩放，空白处补黑。有声音时转为 AAC，无声片段补静音。";
        mergeSummary.Text=clips.Length==0?"请添加至少两个视频":clips.Length+" 个片段    ·    "+
            (clips.All(x=>x.Data!=null && x.Data.Duration>0)?"约 "+Media.Time(clips.Sum(x=>x.Data.Duration)):"时长待确定");
        mergeFile.Text=clips.Length==0?"":OutputFile.Name(clips[0].Path,mergeFormat.Text,0);
        tip.SetToolTip(mergeFile,mergeFile.Text);
        tip.SetToolTip(go,warning==""?"按列表顺序合并为一个文件。":warning);
        if(!busy && !probing && tools!=null) {
            go.Enabled=warning=="";
            footStatus.Text=warning==""?"将合并为一个文件   ·   "+mergeFile.Text:warning;
        }
    }
    async Task StartMerge(string dir) {
        var clips=files.Select(x=>x.Item).ToArray();
        bool fast=mergeMethod.Text==Merge.Fast;
        string format=mergeFormat.Text;
        string warning=Merge.Validate(clips,fast);
        if(warning!=""){Alert(warning);return;}
        SaveConfig();busy=true;
        var stop=batchStop=new Stopper();
        foreach(var row in files){
            row.Locked=true;row.Item.Error="";row.Item.Done=false;row.Item.Destination="";
            row.Item.Status="合并中";tip.SetToolTip(row,row.Item.Path);row.Invalidate();
        }
        UpdateState();footStatus.Text="正在合并 "+clips.Length+" 个片段…";
        string summary="";
        try{
            var progress=new Progress<int>(delegate(int percent){
                if(!busy || batchStop!=stop || stop.Cancelled)return;
                footStatus.Text="正在合并   "+percent+"%   ·   "+clips.Length+" 个片段";
            });
            string dest=await Task.Run(()=>Merge.Join(tools,clips,dir,format,fast,((IProgress<int>)progress).Report,stop));
            foreach(var row in files) {
                row.Item.Destination=dest;row.Item.Done=true;row.Item.Status="已完成";tip.SetToolTip(row,"点击「已完成」定位文件\r\n"+dest);
            }
            summary="合并完成，点击「已完成」定位文件   ·   "+Path.GetFileName(dest);
        }catch(OperationCanceledException){
            foreach(var clip in clips)clip.Status="已停止";
            summary="合并已停止，原始文件保持不变。";
        }catch(Exception ex){
            string message="合并失败。"+(fast?"请尝试兼容合并。":"")+"\r\n"+ex.Message;
            foreach(var clip in clips){clip.Status="合并失败";clip.Error=message;}
            summary="合并失败，点击文件状态查看详情。";
        }finally{
            foreach(var row in files){row.Locked=false;row.Invalidate();}
            busy=false;UpdateState();footStatus.Text=summary;
            if(closeAfter)Close();
        }
    }
}
}
