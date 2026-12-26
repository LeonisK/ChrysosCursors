using System;
using System.Drawing;
using System.IO;

static partial class Pack {
    static double Luma(byte[] p,int pos){
        return .0722*p[pos]+.7152*p[pos+1]+.2126*p[pos+2];
    }
    static void CheckTone(){
        var samples=new byte[]{255,255,255,255, 60,60,60,255, 186,134,164,112, 73,72,71,0};
        ShadePortrait(samples);
        if(samples[0]!=217||samples[1]!=217||samples[2]!=217||samples[4]>=51||
           samples[8]-samples[9]<=52||samples[11]!=112||samples[12]!=73||samples[15]!=0)
            throw new Exception("Highlight, shadow, color or alpha regression");
    }
    public static void CheckColors(Theme theme){
        CheckTone();
        int images=0;
        double mostCovered=0;string coveredRole="";
        for(int k=0;k<SetInfo.Team;k++){
            using(var sheet=new Bitmap("art/"+SetInfo.Id[k]+".png")){
                var cells=Cells(sheet);
                for(int i=0;i<SetInfo.Role.Length;i++){
                    var file=File.ReadAllBytes(theme.PathOf(k,i));
                    PointF hotspot;
                    using(var symbol=Symbol(k,i,out hotspot))
                    for(int j=0;j<SetInfo.Sizes.Length;j++){
                        int n=SetInfo.Sizes[j],offset=BitConverter.ToInt32(file,6+16*j+12)+40;
                        string name=SetInfo.FileName(k,i)+" "+n+"px";
                        var slot=PortraitSlot(i,n);
                        double desired=(i==5?397:405)*1.15*n/512;
                        if(slot.X<0||slot.Y<0||slot.Right>n||slot.Bottom>n||Math.Abs(slot.Width-2-desired)>.51)
                            throw new Exception(name+" clipped or undersized portrait");
                        using(var face=Portrait(sheet,cells[i],slot.Width))
                        using(var marker=Fit(symbol,new Rectangle(0,0,512,512),n,new RectangleF(0,0,n,n))){
                            byte[] src=Pixels(face),mask=Pixels(marker);
                            int visible=0,covered=0;
                            for(int y=0;y<face.Height;y++)
                            for(int x=0;x<face.Width;x++){
                                int u=x+slot.X,v=y+slot.Y;
                                int a=4*(y*face.Width+x),b=offset+4*((n-1-v)*n+u);
                                int arrow=mask[4*(v*n+u)+3];
                                if(src[a+3]>=128){
                                    visible++;
                                    if(arrow>=128)covered++;
                                    if(u==n-1||v==n-1)throw new Exception(name+" cropped silhouette");
                                }
                                if(arrow>0)continue;
                                if(file[b+3]!=src[a+3])throw new Exception(name+" changed character alpha");
                                if(src[a+3]==0)continue;
                                double before=Luma(src,a),after=Luma(file,b);
                                if((before>=220&&Math.Abs(after-.85*before)>.55)||
                                   (before>=25&&before<=70&&after>before*.85+1)||
                                   (before>80&&after>=before))
                                    throw new Exception(name+" incorrect brightness at "+u+","+v+" from "+before+" to "+after+" BGR "+src[a]+","+src[a+1]+","+src[a+2]);
                            }
                            if(visible==0)throw new Exception(name+" missing artwork");
                            double fraction=covered/(double)visible;
                            if(fraction>mostCovered){mostCovered=fraction;coveredRole=name;}
                            if(i==0){
                                int width=0;
                                for(int x=0;x<n;x++)for(int y=0;y<n;y++)if(mask[(y*n+x)*4+3]>=128)width=Math.Max(width,x+1);
                                if(width<.25*n||width>.32*n||hotspot!=new PointF(3,3))throw new Exception(name+" arrow scale or tip");
                            }
                            images++;
                        }
                    }
                }
            }
        }
        Console.WriteLine("{0} portraits: scale, alpha, tone and clipping OK. Most covered by marker: {1:P1} ({2})",images,mostCovered,coveredRole);
        if(mostCovered>.08)throw new Exception("Pointer symbol covers too much of the character");
    }
}
