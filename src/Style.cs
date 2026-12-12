using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.IO;

namespace LightConvert {
static class UI {
    public static float Zoom=1;
    public static int D(int v) { return (int)Math.Round(v*Zoom); }
    public static Rectangle Box(int x,int y,int w,int h) {return new Rectangle(D(x),D(y),D(w),D(h));}
    public static Color C(string value) { return ColorTranslator.FromHtml("#"+value); }
    public static readonly Color Ink=C("192641"), Muted=C("62728B"), Blue=C("2562DC"), Light=C("EBF2FF"), Bg=C("F4F7FC"), Line=C("DFE6F1"), Green=C("088465"), Red=C("C94345");
    public static Font Font(int size,bool bold=false) {return new Font("Microsoft YaHei UI",size*Zoom,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
    public static GraphicsPath Shape(Rectangle r, int radius) {
        GraphicsPath p=new GraphicsPath();int d=Math.Min(Math.Min(r.Height,r.Width),D(radius*2));
        if(d<=1){p.AddRectangle(r);return p;}
        p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
    }
    public static void Round(Graphics g,Rectangle r,Color bg,int radius=8,Color? edge=null) {
        if(r.Width<1 || r.Height<1)return;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var path=Shape(r,radius))using(var brush=new SolidBrush(bg)) {
            g.FillPath(brush,path);
            if(edge.HasValue)using(var pen=new Pen(edge.Value,Zoom))g.DrawPath(pen,path);
        }
    }
    public static void Text(Graphics g,string text,Rectangle r,int size,Color color,bool bold=false,bool center=false) {
        using(var f=Font(size,bold))
            TextRenderer.DrawText(g,text,f,r,color,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding|(center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
    }
    public static void Glyph(Graphics g,string code, Rectangle r,int size,Color color) {
        if(code=="\uE838") {
            var state=g.Save();g.TranslateTransform(r.X,r.Y+(r.Height-r.Width)/2f);g.ScaleTransform(r.Width/20f,r.Width/20f);
            using(var pen=new Pen(color,1.6f){LineJoin=LineJoin.Round}) {
                g.DrawPolygon(pen,new Point[]{new Point(2,4),new Point(8,4),new Point(10,6),new Point(18,6),new Point(18,17),new Point(2,17)});
                g.DrawLine(pen,2,8,18,8);
            }
            g.Restore(state);return;
        }
        using(var f=new Font("Segoe MDL2 Assets",size*Zoom,FontStyle.Regular,GraphicsUnit.Pixel))
            TextRenderer.DrawText(g,code,f,r,color,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine);
    }
    public static void Logo(Graphics g,Rectangle r) {
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var p=Shape(r,10))using(var b=new LinearGradientBrush(r,C("399AFF"),C("234EDE"),50))g.FillPath(b,p);
        var saved=g.Save();g.TranslateTransform(r.X,r.Y);g.ScaleTransform(r.Width/40f,r.Height/40f);
        using(var pen=new Pen(Color.White,3.1f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}) {
            g.DrawLines(pen,new Point[]{new Point(9,16),new Point(29,16),new Point(23,10)});
            g.DrawLines(pen,new Point[]{new Point(31,24),new Point(11,24),new Point(17,30)});
        }
        g.Restore(saved);
    }
    public static Label Label(Control parent,string text,int x,int y,int w,int h,int size=14,bool bold=false,Color? color=null) {
        var l=new Label{Text=text,AutoEllipsis=true,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft,Bounds=Box(x,y,w,h),ForeColor=color??Ink,Font=Font(size,bold),BackColor=Color.Transparent};
        parent.Controls.Add(l);return l;
    }
    public static ActionButton Button(Control parent,string label,int x,int y,int w,int h,Action action,string glyph="",int style=0) {
        var b=new ActionButton{Text=label,Bounds=Box(x,y,w,h),Glyph=glyph,Kind=style,BackColor=parent.BackColor};
        b.Click+=delegate{action();};parent.Controls.Add(b);return b;
    }
}
class Sheet:Panel {
    public Sheet(){DoubleBuffered=true;BackColor=Color.White;ResizeRedraw=true;}
    protected override void OnPaint(PaintEventArgs e) {base.OnPaint(e);using(var p=new Pen(UI.Line,UI.Zoom))e.Graphics.DrawRectangle(p,0,0,Width-1,Height-1);}
}
class ActionButton:Button {
    public int Kind; // 0 outline, 1 primary, 2 navigation, 3 link
    public string Glyph="";
    public bool Active;
    bool over;
    public ActionButton(){DoubleBuffered=true;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;ResizeRedraw=true;UseMnemonic=false;}
    protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){over=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g=e.Graphics;g.Clear(BackColor);
        Color bg=Kind==1?(Enabled?(over?UI.C("164FC7"):UI.Blue):UI.C("ACBFE0")):Active?UI.Light:over&&Enabled?UI.Bg:Kind==0?Color.White:BackColor;
        Color fg=Kind==1?Color.White:!Enabled?UI.C("99A5B8"):Active||over||Kind==3?UI.Blue:Kind==2?UI.Muted:UI.Ink;
        UI.Round(g,new Rectangle(1,1,Width-3,Height-3),bg,8,Focused&&ShowFocusCues?(Color?)UI.C("85AEFF"):Kind==0?(Color?)UI.Line:null);
        int offset=0;
        if(Glyph!="") {
            int icon=Kind==2?18:16;
            int x=UI.D(14);
            if(Kind!=2) {
                using(var font=UI.Font(Kind==1?15:14,Kind==1))
                    x=Text==""?(Width-UI.D(icon))/2:(Width-TextRenderer.MeasureText(g,Text,font,new Size(500,80),TextFormatFlags.NoPadding).Width-UI.D(24))/2;
            }
            UI.Glyph(g,Glyph,new Rectangle(x,0,UI.D(icon+1),Height),icon,fg);
            offset=UI.D(Kind==2?44:24);
        }
        UI.Text(g,Text,new Rectangle(offset,0,Width-offset,Height),Kind==1||Kind==2?15:14,fg,Active||Kind==1,Kind!=2);
    }
}
class DropZone:Control {
    public bool Hot;
    public DropZone(){DoubleBuffered=true;ResizeRedraw=true;Cursor=Cursors.Hand;AccessibleName="添加媒体文件";}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.Clear(Color.White);
        var r=new Rectangle(UI.D(15),UI.D(15),Width-UI.D(30),Height-UI.D(30));
        if(r.Width<10||r.Height<10)return;
        UI.Round(g,r,Hot?UI.Light:UI.C("FAFCFF"),10);
        using(var path=UI.Shape(r,10))using(var pen=new Pen(Hot?UI.Blue:UI.C("C3D3ED"),UI.Zoom*1.3f){DashPattern=new float[]{5,4}})g.DrawPath(pen,path);
        int cx=Width/2,cy=Height/2-UI.D(50);
        var saved=g.Save();g.TranslateTransform(cx,cy);g.ScaleTransform(UI.Zoom,UI.Zoom);
        using(var b=new SolidBrush(UI.C("ECF3FF")))g.FillEllipse(b,-50,-48,100,96);
        var s=g.Save();g.RotateTransform(-14);g.TranslateTransform(-10,-1);
        using(var b=new SolidBrush(UI.C("A9C9FF")))g.FillRectangle(b,-29,-28,55,65);g.Restore(s);
        using(var b=new LinearGradientBrush(new Rectangle(-25,-34,57,70),UI.C("559DFF"),UI.C("2358DE"),68))
            g.FillPolygon(b,new Point[]{new Point(-23,-33),new Point(16,-33),new Point(31,-18),new Point(31,34),new Point(-23,34)});
        g.FillPolygon(Brushes.White,new Point[]{new Point(-5,-11),new Point(13,1),new Point(-5,13)});
        using(var b=new SolidBrush(UI.C("AFD2FF")))g.FillPolygon(b,new Point[]{new Point(16,-33),new Point(16,-18),new Point(31,-18)});
        g.FillEllipse(Brushes.White,14,12,33,33);
        using(var b=new SolidBrush(UI.Green))g.FillEllipse(b,17,15,27,27);
        using(var p=new Pen(Color.White,2.5f)){g.DrawLine(p,24,28,37,28);g.DrawLine(p,30.5f,22,30.5f,35);}
        g.Restore(saved);
        UI.Text(g,Hot?"松开鼠标添加文件":"拖放文件或文件夹到这里",new Rectangle(0,cy+UI.D(64),Width,UI.D(32)),18,UI.Ink,true,true);
        UI.Text(g,"支持批量添加视频和音频",new Rectangle(0,cy+UI.D(99),Width,UI.D(22)),14,UI.Muted,false,true);
        UI.Text(g,"点击选择文件",new Rectangle(0,cy+UI.D(134),Width,UI.D(26)),14,UI.Blue,true,true);
    }
}
class Entry {
    public string Path, Status="等待读取", Error="", Destination="";
    public Media Data;
    public int Percent;
    public bool Probed, Done;
}
class FileRow:Control {
    public Entry Item;
    public bool Active, Locked;
    public int Position;
    public Action Pick,Remove,Open;
    public FileRow(Entry item){Item=item;DoubleBuffered=true;Cursor=Cursors.Hand;ResizeRedraw=true;Height=UI.D(87);AccessibleName=Path.GetFileName(item.Path);}
    protected override void OnMouseClick(MouseEventArgs e) {
        if(!Locked && e.X>Width-UI.D(38)){Remove();return;}
        Pick();
        if(e.X>Width-UI.D(122) && (Item.Error!="" || Item.Done))Open();
    }
    protected override void OnMouseDoubleClick(MouseEventArgs e){if(e.X<Width-UI.D(122))Open();}
    protected override void OnPaint(PaintEventArgs e){
        Graphics g=e.Graphics;g.Clear(Color.White);
        UI.Round(g,new Rectangle(1,1,Width-3,Height-UI.D(7)),Active?UI.C("F1F6FF"):Color.White,8,Active?UI.C("93B6FD"):UI.Line);
        bool audio=Item.Data!=null && Item.Data.Video<0;
        UI.Round(g,UI.Box(13,19,40,42),audio?UI.C("E9F8F5"):UI.C("E3EDFF"),9);
        if(Position>0)UI.Text(g,Position.ToString("00"),UI.Box(13,19,40,42),15,UI.Blue,true,true);
        else UI.Glyph(g,audio?"\uE8D6":"\uE8B2",UI.Box(13,19,40,42),20,audio?UI.Green:UI.Blue);
        int w=Width-UI.D(181);
        UI.Text(g,Path.GetFileName(Item.Path),new Rectangle(UI.D(65),UI.D(14),w,UI.D(25)),14,UI.Ink,true);
        UI.Text(g,Item.Data==null?(Item.Error!=""?"点击状态查看详情":"正在读取媒体信息…"):Item.Data.Summary,new Rectangle(UI.D(65),UI.D(42),w,UI.D(22)),12,UI.Muted);
        Color color=Item.Error!=""?UI.Red:Item.Done?UI.Green:Item.Status=="转换中"?UI.Blue:UI.Muted;
        UI.Text(g,Item.Status=="转换中"?Item.Percent+"%":Item.Status,new Rectangle(Width-UI.D(117),UI.D(23),UI.D(79),UI.D(32)),13,color,false,true);
        if(!Locked) UI.Glyph(g,"\uE711",new Rectangle(Width-UI.D(37),UI.D(24),UI.D(31),UI.D(30)),12,UI.Muted);
        if(Item.Status=="转换中")UI.Round(g,new Rectangle(UI.D(10),UI.D(72),(Width-UI.D(20))*Item.Percent/100,UI.D(3)),UI.Blue,2);
    }
}
}
