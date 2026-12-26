using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

class Check {
    [STAThread] public static int Main(){
        try{Run();return 0;}catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
    static void Run(){
        var hashes=new HashSet<string>();
        var seen=new Dictionary<int,Point>();
        int count=0;
        using(var theme=new Theme())
        using(var hash=SHA256.Create())
        using(var sheet=new Bitmap(80*16,80*SetInfo.Id.Length))
        using(var g=Graphics.FromImage(sheet))
        using(var small=new Bitmap(32*16,32*SetInfo.Id.Length))
        using(var gs=Graphics.FromImage(small)){
            for(int k=0;k<SetInfo.Id.Length;k++)for(int i=0;i<16;i++){
                string path=theme.PathOf(k,i);
                var bytes=File.ReadAllBytes(path);
                if(k!=SetInfo.Team){
                    if(!hashes.Add(Convert.ToBase64String(hash.ComputeHash(bytes))))throw new Exception("Duplicate "+path);
                } else if(!File.ReadAllBytes(theme.PathOf(SetInfo.Owner(k,i),i)).SequenceEqual(bytes))throw new Exception("Lineup "+i);
                int x=i*80,y=k*80;
                var bg=(i+k)%2==0?Brushes.FloralWhite:Brushes.MidnightBlue;
                g.FillRectangle(bg,x,y,80,80);gs.FillRectangle(bg,i*32,k*32,32,32);
                if(BitConverter.ToUInt16(bytes,2)!=2||BitConverter.ToUInt16(bytes,4)!=SetInfo.Sizes.Length)throw new InvalidDataException(path);
                for(int j=0;j<SetInfo.Sizes.Length;j++){
                    int n=SetInfo.Sizes[j], p=6+j*16;
                    int hx=BitConverter.ToUInt16(bytes,p+4),hy=BitConverter.ToUInt16(bytes,p+6);
                    int offset=BitConverter.ToInt32(bytes,p+12);
                    if(bytes[p]!=(byte)n||hx>=n||hy>=n)throw new Exception("Bad directory "+path);
                    int key=i*1000+n;
                    if(k==0)seen[key]=new Point(hx,hy);
                    if(seen[key]!=new Point(hx,hy))throw new Exception("Inconsistent hot spot "+path);
                    // The contact point or its immediate edge must have visible ink.
                    int alpha=0;
                    for(int yy=Math.Max(0,hy-1);yy<Math.Min(n,hy+2);yy++)
                    for(int xx=Math.Max(0,hx-1);xx<Math.Min(n,hx+2);xx++)
                        alpha=Math.Max(alpha,(int)bytes[offset+40+((n-1-yy)*n+xx)*4+3]);
                    if(alpha<70)throw new Exception("Empty hotspot in "+path+" at "+n);
                    using(var c=new NativeCursor(path,n)){
                        if(n==64)c.Check(n,g,x+8,y+8,hx,hy);
                        else if(n==32)c.Check(n,gs,i*32,k*32,hx,hy);
                        else using(var b=new Bitmap(n,n))using(var draw=Graphics.FromImage(b))c.Check(n,draw,0,0,hx,hy);
                    }
                    count++;
                }
                theme.Get(k,i,96);theme.Art(k,i);
            }
            Pack.CheckColors(theme);
            sheet.Save("build/check.png",ImageFormat.Png);small.Save("build/small.png",ImageFormat.Png);
            Console.WriteLine("{0} unique cursors, {1} Win32 size, rendering and hotspot checks OK",hashes.Count,count);
            new Settings(Path.GetFullPath("build/QA-"+Guid.NewGuid().ToString("N"))).Test(theme);
        }
    }
}
