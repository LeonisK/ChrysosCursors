using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Collections.Generic;

// Build .cur files from the original transparent sheets. No network or game files required.
static partial class Pack {
    static readonly Color Ink=Color.FromArgb(24,28,54), Gold=Color.FromArgb(231,185,108);
    static readonly Color Rim=Color.FromArgb(151,166,190);
    static readonly Dictionary<string,byte[]> mixed=new Dictionary<string,byte[]>();
    static byte[] Bytes(Action<BinaryWriter> body){
        using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){body(w);w.Flush();return m.ToArray();}
    }
    static byte[] Pixels(Bitmap b){
        var data=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try {
            var pixels=new byte[b.Width*b.Height*4];
            Marshal.Copy(data.Scan0,pixels,0,pixels.Length);
            return pixels;
        } finally {b.UnlockBits(data);}
    }
    // Find the transparent gutter nearest each quarter, then trim each cell independently.
    static int[] Cuts(int[] projection){
        int n=projection.Length;
        var cuts=new int[]{0,0,0,0,n};
        for(int i=1;i<4;i++){
            int mid=i*n/4, r=n/24;
            cuts[i]=Enumerable.Range(mid-r,r*2).OrderBy(x=>projection[x]+projection[x-1])
                .ThenBy(x=>Math.Abs(x-mid)).First();
            if(projection[cuts[i]]>9)Console.WriteLine("Check gutter at "+cuts[i]+", pixels="+projection[cuts[i]]);
        }
        return cuts;
    }
    static Rectangle[] Cells(Bitmap sheet){
        int w=sheet.Width,h=sheet.Height;
        byte[] p=Pixels(sheet);
        int[] px=new int[w],py=new int[h];
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            if(p[(y*w+x)*4+3]<128)continue;
            px[x]++;py[y]++;
        }
        var cx=Cuts(px);var cy=Cuts(py);
        var boxes=new Rectangle[16];
        for(int i=0;i<16;i++){
            int l=cx[i%4],r=cx[i%4+1],t=cy[i/4],b=cy[i/4+1];
            int x0=r,x1=l,y0=b,y1=t,count=0;
            for(int y=t;y<b;y++)for(int x=l;x<r;x++){
                if(p[(y*w+x)*4+3]<100)continue;
                x0=Math.Min(x0,x);x1=Math.Max(x1,x);y0=Math.Min(y0,y);y1=Math.Max(y1,y);count++;
            }
            if(count<(r-l)*(b-t)*.14 || count>(r-l)*(b-t)*.91)
                throw new InvalidDataException("Check opacity in cell "+i);
            boxes[i]=Rectangle.FromLTRB(Math.Max(l,x0-2),Math.Max(t,y0-2),Math.Min(r,x1+3),Math.Min(b,y1+3));
        }
        return boxes;
    }
    static void Quality(Graphics g){
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        g.CompositingQuality=CompositingQuality.HighQuality;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.SmoothingMode=SmoothingMode.AntiAlias;
    }
    static Bitmap Fit(Bitmap input,Rectangle cell,int size,RectangleF dest){
        var b=new Bitmap(size,size,PixelFormat.Format32bppArgb);
        float d=Math.Min(dest.Width/cell.Width,dest.Height/cell.Height);
        float w=cell.Width*d,h=cell.Height*d;
        using(var g=Graphics.FromImage(b)){
            Quality(g);
            g.DrawImage(input,new RectangleF(dest.X+(dest.Width-w)/2,dest.Y+(dest.Height-h)/2,w,h),cell,GraphicsUnit.Pixel);
        }
        return b;
    }
    static PointF[] Points(params float[] v){
        var p=new PointF[v.Length/2];
        for(int i=0;i<p.Length;i++)p[i]=new PointF(v[2*i],v[2*i+1]);return p;
    }
    static Pen Stroke(Color c,float width){
        return new Pen(c,width){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round};
    }
    static void Paint(Graphics g,GraphicsPath path,Color fill){
        using(var rim=Stroke(Rim,5.7f))using(var edge=Stroke(Ink,3.8f))
        using(var brush=new SolidBrush(fill)){
            g.DrawPath(rim,path);g.DrawPath(edge,path);g.FillPath(brush,path);
        }
    }
    static void Shape(Graphics g,Color color,params float[] vertices){
        using(var p=new GraphicsPath()){p.AddPolygon(Points(vertices));Paint(g,p,color);}
    }
    // Marker geometry and hit point share one coordinate space, independent of the portrait.
    static PointF Glyph(Graphics g,int i,Color color){
        // Tint only the pointer symbol. Keep large fills away from pure white.
        var light=Color.FromArgb((color.R+180)/2,(color.G+190)/2,(color.B+208)/2);
        using(var dark=new SolidBrush(Ink))using(var tint=new SolidBrush(color))
        using(var gold=new SolidBrush(Gold))using(var line=Stroke(Ink,3.3f)){
            switch(i){
            case 0:
            case 1:
            case 2:
                Shape(g,light,4,4,37,19,22,23,16,37);
                g.FillPolygon(tint,Points(5,5,22,22,16,34));
                g.FillPolygon(gold,Points(6,6,34,19,22,21));
                g.FillPolygon(dark,Points(5,5,24,20,21,23));
                if(i==1){
                    using(var p=new GraphicsPath()){p.AddEllipse(25,22,20,20);Paint(g,p,Gold);}
                    using(var pen=Stroke(Ink,3.2f)){g.DrawArc(pen,31,26,8,7,180,260);g.DrawLine(pen,35,33,35,34);}
                    g.FillEllipse(dark,33.3f,36,3.4f,3.4f);
                }else if(i==2){
                    using(var p=new GraphicsPath()){p.AddEllipse(25,22,20,20);Paint(g,p,light);}
                    g.DrawLines(line,Points(35,26,35,32,40,35));
                }
                return new PointF(3,3);
            case 3:
                Shape(g,light,5,5,33,5,32,12,23,21,32,30,33,37,5,37,6,30,15,21,6,12);
                g.FillPolygon(gold,Points(9,10,29,10,19,21));
                g.FillPolygon(tint,Points(9,33,29,33,19,25));
                return new PointF(19,21);
            case 4:
                using(var p=new GraphicsPath()){
                    p.AddPolygon(Points(19,4,23,4,23,19,38,19,38,23,23,23,23,38,19,38,19,23,4,23,4,19,19,19));
                    Paint(g,p,light);
                }
                g.FillEllipse(dark,18,18,6,6);
                return new PointF(21,21);
            case 5:
                Shape(g,light,5,6,14,8,23,6,23,11,16,13,16,45,23,47,23,52,14,50,5,52,5,47,12,45,12,13,5,11);
                return new PointF(14,29);
            case 6:
                Shape(g,Gold,4,35,7,20,24,4,36,5,34,17,19,32);
                g.DrawLine(line,5,34,16,23);g.FillEllipse(dark,13,19,7,7);
                return new PointF(3,36);
            case 7:
                using(var p=new GraphicsPath()){p.AddEllipse(5,5,32,32);Paint(g,p,light);}
                using(var pen=Stroke(Color.FromArgb(210,41,67),5)){
                    g.DrawEllipse(pen,8,8,26,26);g.DrawLine(pen,12,12,30,30);
                }
                return new PointF(21,21);
            case 8:
                Shape(g,Gold,23,4,31,14,26,14,26,20,32,20,32,15,42,23,32,31,32,26,26,26,26,32,31,32,23,42,15,32,20,32,20,26,14,26,14,31,4,23,14,15,14,20,20,20,20,14,15,14);
                return new PointF(23,23);
            case 9:case 10:case 12:case 13:
                var state=g.Save();
                g.TranslateTransform(24,24);
                g.RotateTransform(i==10?-45:i==12?90:i==13?45:0);
                Shape(g,light,-20,0,-8,-10,-8,-3,8,-3,8,-10,20,0,8,10,8,3,-8,3,-8,10);
                g.FillPolygon(tint,Points(-17,0,-9,-7,-9,7));
                g.FillPolygon(tint,Points(17,0,9,-7,9,7));
                g.Restore(state);return new PointF(24,24);
            case 11:
                using(var p=new GraphicsPath()){
                    p.AddLine(11,25,11,8);p.AddBezier(11,8,11,2,19,2,19,8);
                    p.AddLines(Points(19,8,19,18,25,18,26,20,31,20,33,23,38,24,38,33,32,43,15,43,4,29));
                    p.AddBezier(4,29,2,23,7,21,11,25);p.CloseFigure();Paint(g,p,light);
                }
                g.FillRectangle(tint,15,38,17,4);
                g.DrawLine(line,25,19,25,25);g.DrawLine(line,32,22,32,27);
                return new PointF(15,4);
            case 14:
                Shape(g,light,18,4,32,22,22,22,22,39,14,39,14,22,4,22);
                return new PointF(18,3);
            default:
                using(var p=new GraphicsPath()){
                    p.AddBezier(19,41,15,33,4,26,4,18);p.AddBezier(4,18,4,-1,34,-1,34,18);
                    p.AddBezier(34,18,34,26,23,33,19,41);p.CloseFigure();Paint(g,p,color);
                }
                g.FillEllipse(dark,12,11,14,14);using(var center=new SolidBrush(light))g.FillEllipse(center,15,14,8,8);
                return new PointF(19,41);
            }
        }
    }
    // One resample at the destination size, preserving the original edge alpha.
    static Bitmap Portrait(Bitmap sheet,Rectangle cell,int side){
        return Fit(sheet,cell,side,new RectangleF(1,1,side-2,side-2));
    }
    static Rectangle PortraitSlot(int role,int n){
        // Enlarge within the original native canvas, anchored toward the bottom
        // right so the upper left remains clear for the pointer symbol.
        int original=role==5?397:405;
        int side=Math.Min(n,(int)Math.Round(original*1.15*n/512.0)+2);
        return new Rectangle(n-side,n-side,side,side);
    }
    static double Smooth(double low,double high,double value){
        double f=Math.Max(0,Math.Min(1,(value-low)/(high-low)));
        return f*f*(3-2*f);
    }
    static byte Channel(double value){
        return (byte)Math.Max(0,Math.Min(255,(int)(value+.5)));
    }
    static void ShadePortrait(byte[] p){
        // Work in displayed luma instead of clipping individual color channels.
        // Keep midtones open, deepen dark linework, roll near-white toward 85%.
        for(int i=0;i<p.Length;i+=4){
            if(p[i+3]==0)continue;
            double y=.0722*p[i]+.7152*p[i+1]+.2126*p[i+2];
            double gain=.72+.19*Smooth(22,148,y)-.06*Smooth(150,220,y);
            double luma=y*gain,chroma=gain*1.16;
            // Already saturated colors need less separation to stay in gamut.
            double low=Math.Min(p[i],Math.Min(p[i+1],p[i+2]));
            if(y>low)chroma=Math.Min(chroma,luma/(y-low));
            for(int c=i;c<i+3;c++)p[c]=Channel(luma+(p[c]-y)*chroma);
        }
    }
    static Bitmap Symbol(int k,int i,out PointF hotspot){
        var marker=new Bitmap(512,512,PixelFormat.Format32bppArgb);
        using(var g=Graphics.FromImage(marker)){
            Quality(g);
            // Shrink around the arrow tip. Map the hit point with the same
            // transform, including centered symbols and the text insertion bar.
            const float scale=.70f,pivot=3f;
            g.ScaleTransform(5.12f,5.12f);
            g.TranslateTransform(pivot*(1-scale),pivot*(1-scale));
            g.ScaleTransform(scale,scale);
            var hit=Glyph(g,i,ColorTranslator.FromHtml("#"+SetInfo.Accent[k]));
            hotspot=new PointF(pivot+(hit.X-pivot)*scale,pivot+(hit.Y-pivot)*scale);
        }
        return marker;
    }
    static byte[] CursorArt(Bitmap sheet,Rectangle cell,Bitmap marker,int role,int n){
        var slot=PortraitSlot(role,n);
        using(var face=Portrait(sheet,cell,slot.Width))
        using(var arrow=Fit(marker,new Rectangle(0,0,marker.Width,marker.Height),n,new RectangleF(0,0,n,n))){
            // DIB stores straight BGRA. Avoid a second GDI+ conversion through
            // premultiplied alpha, which changes fine semi-transparent edges.
            var portrait=Pixels(face);
            ShadePortrait(portrait);
            var pixels=Pixels(arrow);
            for(int y=0;y<face.Height;y++)for(int x=0;x<face.Width;x++){
                int u=x+slot.X,v=y+slot.Y;
                if(u<0||v<0||u>=n||v>=n)continue;
                int src=(y*face.Width+x)*4,dst=(v*n+u)*4;
                int alpha=pixels[dst+3];
                if(alpha==0){
                    for(int c=0;c<4;c++)pixels[dst+c]=portrait[src+c];
                }else if(alpha!=255&&portrait[src+3]!=0){
                    int front=alpha*255,back=(255-alpha)*portrait[src+3],sum=front+back;
                    for(int c=0;c<3;c++)
                        pixels[dst+c]=(byte)((pixels[dst+c]*front+portrait[src+c]*back+sum/2)/sum);
                    pixels[dst+3]=(byte)((sum+127)/255);
                }
            }
            return pixels;
        }
    }
    static byte[] Dib(int n,byte[] p){
        int stride=((n+31)/32)*4;
        return Bytes(w=>{
            w.Write(40);w.Write(n);w.Write(n*2);w.Write((short)1);w.Write((short)32);
            w.Write(0);w.Write(n*(n*4+stride));w.Write(new byte[16]);
            byte[] mask=new byte[n*stride];
            for(int y=n-1;y>=0;y--){
                w.Write(p,y*4*n,n*4);
                for(int x=0;x<n;x++)if(p[(y*n+x)*4+3]==0)
                    mask[(n-1-y)*stride+x/8]|=(byte)(128>>(x%8));
            }
            w.Write(mask);
        });
    }
    static byte[] Cur(Bitmap sheet,Rectangle cell,Bitmap marker,int role,PointF hot,bool icon=false){
        int[] sizes=icon?new[]{256,128,64,48,32,24,16}:SetInfo.Sizes;
        return Bytes(w=>{
            w.Write((short)0);w.Write((short)(icon?1:2));w.Write((short)sizes.Length);
            int offset=6+16*sizes.Length;
            var data=new List<byte[]>();
            foreach(int n in sizes){
                var dib=Dib(n,CursorArt(sheet,cell,marker,role,n));
                w.Write((byte)n);w.Write((byte)n);w.Write((short)0);
                w.Write((short)(icon?1:Math.Floor(hot.X*n/100)));
                w.Write((short)(icon?32:Math.Floor(hot.Y*n/100)));
                w.Write(dib.Length);w.Write(offset);offset+=dib.Length;data.Add(dib);
            }
            foreach(var bytes in data)w.Write(bytes);
        });
    }
    static void Add(ZipArchive zip,string name,byte[] bytes){
        var e=zip.CreateEntry(name);
        e.LastWriteTime=new DateTimeOffset(2025,11,5,0,0,0,TimeSpan.Zero);
        using(var f=e.Open())f.Write(bytes,0,bytes.Length);
    }
    public static void Main(){
        if(SetInfo.Pose.Length!=SetInfo.Team || SetInfo.Lineup.Distinct().Count()!=SetInfo.Team ||
           SetInfo.Pose.SelectMany(p=>p).Distinct().Count()!=SetInfo.Team*16)throw new Exception("Invalid cast");
        using(var z=new ZipArchive(File.Create("build/pack.zip"),ZipArchiveMode.Create))
        using(var a=new ZipArchive(File.Create("build/art.zip"),ZipArchiveMode.Create)){
            for(int k=0;k<SetInfo.Team;k++){
                Console.WriteLine(SetInfo.Id[k]);
                using(var sheet=new Bitmap("art/"+SetInfo.Id[k]+".png")){
                    var cells=Cells(sheet);
                    using(var portrait=Portrait(sheet,cells[0],144))
                    using(var ms=new MemoryStream()){
                        portrait.Save(ms,ImageFormat.Png);Add(a,SetInfo.Id[k]+".png",ms.ToArray());
                    }
                    for(int i=0;i<16;i++){
                        PointF hot;
                        using(var marker=Symbol(k,i,out hot)){
                            var data=Cur(sheet,cells[i],marker,i,hot);
                            Add(z,SetInfo.FileName(k,i),data);
                            if(k==SetInfo.Lineup[i])mixed.Add(SetInfo.FileName(SetInfo.Team,i),data);
                            if(k==0&&i==0)File.WriteAllBytes("build/main.ico",Cur(sheet,cells[i],marker,i,hot,true));
                        }
                    }
                }
            }
            foreach(var pair in mixed)Add(z,pair.Key,pair.Value);
        }
        using(var src=new Bitmap("art/Sky.png"))using(var sky=new Bitmap(864,648)){
            using(var g=Graphics.FromImage(sky)){Quality(g);g.DrawImage(src,0,0,864,648);}
            sky.Save("build/sky.jpg",ImageFormat.Jpeg);
        }
    }
}
