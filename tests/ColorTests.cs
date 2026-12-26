using System;
using System.Drawing;
using System.IO;

// Render the picker at the same size as each native cursor's character. Compare
// the actual .cur payload outside the pointer symbol, including hair/edge alpha.
static partial class Pack {
    public static void CheckColors(Theme theme){
        int images=0;
        for(int k=0;k<SetInfo.Team;k++){
            using(var sheet=new Bitmap("art/"+SetInfo.Id[k]+".png")){
                var cells=Cells(sheet);
                for(int i=0;i<SetInfo.Role.Length;i++){
                    var file=File.ReadAllBytes(theme.PathOf(k,i));
                    for(int j=0;j<SetInfo.Sizes.Length;j++){
                        int n=SetInfo.Sizes[j],offset=BitConverter.ToInt32(file,6+16*j+12)+40;
                        var slot=PortraitSlot(i,n);
                        using(var face=Portrait(sheet,cells[i],slot.Width)){
                            byte[] src=Pixels(face);
                            int compared=0;
                            for(int y=0;y<face.Height;y++)
                            for(int x=0;x<face.Width;x++){
                                int u=x+slot.X,v=y+slot.Y;
                                if(u<0||v<0||u>=n||v>=n||(u<n*.55&&v<n*.62))continue;
                                int a=4*(y*face.Width+x),b=offset+4*((n-1-v)*n+u);
                                if(src[a+3]==0&&file[b+3]==0)continue;
                                for(int t=0;t<4;t++){
                                    if(src[a+t]!=file[b+t])
                                        throw new Exception(string.Format("{0} {1}px at {2},{3} channel {4} picker {5} / cursor {6}",
                                            SetInfo.FileName(k,i),n,u,v,t,src[a+t],file[b+t]));
                                }
                                compared++;
                            }
                            if(compared==0)throw new Exception("Missing cursor artwork");
                            images++;
                        }
                    }
                }
            }
        }
        Console.WriteLine("Picker color and alpha match for {0} character images",images);
    }
}
