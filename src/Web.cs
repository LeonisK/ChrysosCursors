using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class Web {
    static string Png(BitmapSource src,int side){
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(new TransformedBitmap(src,new ScaleTransform((double)side/src.PixelWidth,(double)side/src.PixelHeight))));
        using(var ms=new MemoryStream()){
            png.Save(ms);return "data:image/png;base64,"+Convert.ToBase64String(ms.ToArray());
        }
    }
    static object CursorData(Theme theme,int k,int i){
        var raw=File.ReadAllBytes(theme.PathOf(k,i));
        var spots=SetInfo.Options.Select(n=>{
            int offset=6+16*Array.IndexOf(SetInfo.Sizes,n);
            return new[]{BitConverter.ToUInt16(raw,offset+4),BitConverter.ToUInt16(raw,offset+6)};
        }).ToArray();
        return new {png=Png(theme.Art(k,i),128),spots=spots,title=SetInfo.Caption(k,i)};
    }
    [STAThread]public static void Main(){
        using(var theme=new Theme()){
            var cast=Enumerable.Range(0,SetInfo.Team).Select(k=>new {
                face=Png(theme.Portrait(k),104),
                poses=Enumerable.Range(0,16).Select(i=>CursorData(theme,k,i)).ToArray()
            }).ToArray();
            var json=new JavaScriptSerializer{MaxJsonLength=64000000};
            var data=new {cast=cast,names=SetInfo.Name,roles=SetInfo.Label,lineup=SetInfo.Lineup,sizes=SetInfo.Options,tones=PointerTone.Tables.Select(t=>t.Select(c=>(int)c).ToArray()).ToArray()};
            string output=File.ReadAllText("src/demo.html")
                .Replace("/*SKY*/","data:image/jpeg;base64,"+Convert.ToBase64String(File.ReadAllBytes("build/sky.jpg")))
                .Replace("/*PACK*/",json.Serialize(data));
            File.WriteAllText("release/悬停试用.html",output,new UTF8Encoding(false));
        }
    }
}
