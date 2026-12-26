# ALAN / TEAM V81. Regenerate the package icon from its approved vector design.
# The build consumes icon.png directly. This optional renderer uses Windows GDI+.
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -eq 'Core') {
    & powershell.exe -NoProfile -File $PSCommandPath
    if ($LASTEXITCODE) { throw 'Windows PowerShell icon rendering failed.' }
    return
}
Add-Type -AssemblyName System.Drawing
$source = @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Text.RegularExpressions;
public static class BetterEmotesIcon {
    const string D="#0D141B", W="#F7F3DF", Grid="#19232C";
    static Graphics g;
    static Color C(string s) { return ColorTranslator.FromHtml(s); }
    static void Box(string s,float x,float y,float w,float h) {
        using(var b=new SolidBrush(C(s)))g.FillRectangle(b,x,y,w,h);
    }
    static void Line(string s,float w,float x,float y,float a,float b,bool round=false){
        using(var p=new Pen(C(s),w)){
            if(round)p.StartCap=p.EndCap=LineCap.Round;
            g.DrawLine(p,x,y,a,b);
        }
    }
    static void Circle(string s,float x,float y,float r,float width=0){
        if(width>0){using(var p=new Pen(C(s),width))g.DrawEllipse(p,x-r,y-r,r*2,r*2);}
        else {using(var b=new SolidBrush(C(s)))g.FillEllipse(b,x-r,y-r,r*2,r*2);}
    }
    static void Shape(string s,string path,float width=0) {
        var t=Regex.Matches(path,@"[MLCZ]|-?\d+(?:\.\d+)?");
        int i=0; Func<float> n = () => float.Parse(t[i++].Value,CultureInfo.InvariantCulture);
        using(var p=new GraphicsPath()){
            PointF a=default(PointF); string op="";
            while(i<t.Count){
                if(char.IsLetter(t[i].Value[0]))op=t[i++].Value;
                switch(op){
                    case "M": p.StartFigure();a=new PointF(n(),n());op="L";break;
                    case "L": PointF b=new PointF(n(),n());p.AddLine(a,b);a=b;break;
                    case "C": PointF u=new PointF(n(),n()),v=new PointF(n(),n()),q=new PointF(n(),n());p.AddBezier(a,u,v,q);a=q;break;
                    case "Z": p.CloseFigure();op="";break;
                    default: throw new InvalidOperationException(path);
                }
            }
            if(width==0){using(var b=new SolidBrush(C(s)))g.FillPath(b,p);}
            else {using(var pen=new Pen(C(s),width)){pen.LineJoin=LineJoin.Round;g.DrawPath(pen,p);}
            }
        }
    }
    static void Txt(string s,float x,float y,float px,string color, string family="Consolas",bool bold=true) {
        using(var f=new Font(family,px,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(C(color)))g.DrawString(s,f,b,x,y);
    }
    static void Frame(string a,string id,string title){
        g.Clear(C(D));
        for(int i=8;i<256;i+=16){Line(Grid,.7f,i,0,i,255);Line(Grid,.7f,0,i,255,i);}
        Shape(a,"M0 0 256 0 256 9 0 9Z");
        Txt("ALAN / TEAM",11,13,17,W);Txt("V81."+id,178,14,16,a);
        foreach(int x in new[]{19,237})foreach(int y in new[]{46,194}){
            Line(a,4,x,y,x+(x==19?20:-20),y);Line(a,4,x,y,x,y+(y==46?20:-20));
        }
        Shape(a,"M0 208 256 208 256 256 0 256Z");
        float size=title.Length<=9?35:title.Length==10?34:title.Length==11?30:title.Length==12?28:26;
        Txt(title,8,232-size*.61f,size,D);
        for(int i=0;i<3;i++)Line(D,7,211+14*i,246,221+14*i,218);
    }
    const string Orange="#FF833E", Rust="#C54E25", Glass="#33304B";
    static void Helm(float x,float y,float size,float angle,string shell,string light,string glass,bool flip=false){
        var st=g.Save();g.TranslateTransform(x,y);g.RotateTransform(angle);g.ScaleTransform((flip?-1:1)*size,size);
        string outline="M-44 1 C-44 -25 -28 -38 -6 -38 L6 -38 C30 -38 44 -22 44 0 L41 18 31 32 16 38 -21 38 -39 22Z";
        Shape(D,outline,8);Shape(shell,outline);
        Shape(D,"M-36 1 C-36 -12 -27 -20 -14 -20 L30 -20 C41 -20 49 -12 49 0 L49 6 C49 15 42 22 32 22 L-16 22 C-29 22 -36 13 -36 1Z");
        Shape(glass,"M-29 1 C-29 -8 -22 -13 -13 -13 L29 -13 C37 -13 42 -8 42 0 L42 5 C42 12 37 15 29 15 L-14 15 C-23 15 -29 10 -29 1Z");
        Shape(W,"M-21 7 -21 -1 -14 -7 17 -7 10 0 -12 0Z");
        Shape(light,"M15 0 22 -7 33 -7 26 0Z");
        Box(D,-49,-11,15,29);Box(glass,-46,-8,9,22);
        Shape(D,"M-6 17 33 17 33 34 28 41 -3 41 -6 36Z");
        for(int i=0;i<3;i++)Box(glass,0+i*10,25,5,10);
        g.Restore(st);
    }
    static void Jacket(float x,float y,float scale){
        var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(scale,scale);
        Shape(Orange,"M-71 56 -63 17 -40 1 -19 -5 30 -5 62 13 76 56Z");
        Shape(Rust,"M-71 56 -63 28 -42 12 -50 56Z");
        Shape(D,"M-43 0 -26 0 -13 56 -30 56Z M39 0 24 0 11 56 28 56Z");
        Box(D,-16,26,33,17);Box(W,-13,29,27,11);Box(D,-8,33,17,3);g.Restore(st);
    }
    static void EmoteA(string a){
        Circle("#3F3655",124,122,69,2);
        Jacket(98,136,1);
        Helm(92,97,1.05f,-5,Orange,a,Glass);
        Shape(Orange,"M129 192 141 164 189 161 212 192Z");
        Shape(D,"M134 192 148 156 192 161 196 183 146 186 144 192Z");
        Shape(a,"M148 162 190 161 191 178 147 179Z");
        var st=g.Save();g.TranslateTransform(172,128);g.RotateTransform(-7);
        string glove="M-21 37 -37 19 -42 2 C-44 -10 -32 -14 -27 -5 L-24 2 -24 -15 C-24 -27 -10 -27 -10 -16 L-10 -62 C-10 -78 7 -78 7 -62 L7 -19 C7 -30 22 -30 22 -18 L22 -9 C22 -19 36 -18 36 -7 L36 10 27 31 20 37Z";
        Shape(D,glove,9);Shape(W,glove);
        Shape("#D7BFEE","M-41 0 -30 12 -19 27 29 27 20 37 -21 37 -37 19Z");
        Line(D,4,-10,-18,-10,-3,true);Line(D,4,7,-20,7,-4,true);Line(D,4,22,-11,22,-4,true);
        g.Restore(st);
        Line(a,5,137,60,145,74);Line(a,5,198,60,189,74);Line(a,5,216,83,199,87);
    }
    static void Render(string path,string a,string id,string slug,Action<string> draw) {
        using(var b=new Bitmap(1024,1024))
        using(g=Graphics.FromImage(b)){
            g.ScaleTransform(4,4);g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            Frame(a,id,slug);draw(a);
            using(var small=Scale(b,256)) small.Save(path,ImageFormat.Png);
        }
    }
    static Bitmap Scale(Image src,int size){
        var b=new Bitmap(size,size,PixelFormat.Format24bppRgb);
        using(var p=Graphics.FromImage(b))using(var att=new ImageAttributes()){
            p.InterpolationMode=InterpolationMode.HighQualityBicubic;p.PixelOffsetMode=PixelOffsetMode.Half;
            att.SetWrapMode(WrapMode.TileFlipXY);
            p.DrawImage(src,new Rectangle(0,0,size,size),0,0,src.Width,src.Height,GraphicsUnit.Pixel,att);
        }return b;
    }
    public static void Run(string path) {
        Render(path,"#C299FF","04","BETTEREMOTES",EmoteA);
    }
}
'@
Add-Type -TypeDefinition $source -ReferencedAssemblies System.Drawing
[BetterEmotesIcon]::Run((Join-Path $PSScriptRoot 'icon.png'))
