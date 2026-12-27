using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Interop;
using Microsoft.Win32.SafeHandles;

sealed class NativeCursor : SafeHandleZeroOrMinusOneIsInvalid {
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr LoadImage(IntPtr h,string path,int type,int cx,int cy,uint flags);
    [DllImport("user32.dll",SetLastError=true)] static extern IntPtr CopyImage(IntPtr image,uint type,int width,int height,uint flags);
    [DllImport("gdi32.dll",SetLastError=true)] static extern int GetBitmapBits(IntPtr h,int bytes,byte[] content);
    [DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr h,out IconInfo ii);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr LoadCursor(IntPtr instance,IntPtr id);
    [DllImport("gdi32.dll",EntryPoint="GetObjectW")]
    static extern int GetBitmapInfo(IntPtr bitmap,int bytes,out BitmapInfo info);
    [StructLayout(LayoutKind.Sequential)]
    struct BitmapInfo {
        public int type,width,height,stride;
        public ushort planes,bitsPerPixel;
        public IntPtr bits;
    }
    public static int ArrowWidth(){
        // LoadCursor returns a shared handle. GetIconInfo creates private bitmap copies.
        IntPtr arrow=LoadCursor(IntPtr.Zero,(IntPtr)systemRoles[0]);
        IconInfo icon;
        if(arrow==IntPtr.Zero||!GetIconInfo(arrow,out icon))return 0;
        try{
            BitmapInfo bitmap;
            return GetBitmapInfo(icon.color,Marshal.SizeOf(typeof(BitmapInfo)),out bitmap)>0?bitmap.width:0;
        }finally{
            if(icon.color!=IntPtr.Zero)DeleteObject(icon.color);
            if(icon.mask!=IntPtr.Zero)DeleteObject(icon.mask);
        }
    }
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr hdc,int x,int y,IntPtr h,int w,int height,int frame,IntPtr brush,int flags);
    [StructLayout(LayoutKind.Sequential)] struct IconInfo {public int icon,x,y;public IntPtr mask,color;}
    public NativeCursor(string path,int size):base(true){
        SetHandle(LoadImage(IntPtr.Zero,path,2,size,size,16));
        if(IsInvalid)throw new Win32Exception(Marshal.GetLastWin32Error(),Path.GetFileName(path)+" "+size+" error "+Marshal.GetLastWin32Error());
    }
    // CopyImage flattens an ANI to its first frame. Retain the verified RIFF
    // bytes so the original animation also survives retries and file changes.
    [DllImport("user32.dll",SetLastError=true)]
    static extern IntPtr CreateIconFromResourceEx(byte[] data,uint length,bool icon,uint version,int width,int height,uint flags);
    readonly byte[] animation;
    readonly int animationSize;
    NativeCursor(byte[] data,int size):base(true){
        animation=data;animationSize=size;
        SetHandle(CreateIconFromResourceEx(data,(uint)data.Length,false,0x30000,size,size,0));
        if(IsInvalid)throw new Win32Exception(Marshal.GetLastWin32Error());
    }
    NativeCursor Duplicate(){
        return animation==null?new NativeCursor(handle):new NativeCursor(animation,animationSize);
    }
    // LoadCursor returns a shared object. Ordinary static cursors need a private copy.
    NativeCursor(IntPtr source):base(true){
        if(source==IntPtr.Zero)throw new IOException("无法读取当前指针，未应用临时方案。");
        SetHandle(CopyImage(source,2,0,0,0));
        if(IsInvalid)throw new Win32Exception(Marshal.GetLastWin32Error());
    }
    static IntPtr Live(int role){
#if QA
        if(TestDesktop[role]!=null)return TestDesktop[role].DangerousGetHandle();
#endif
        return LoadCursor(IntPtr.Zero,(IntPtr)systemRoles[role]);
    }
    public static NativeCursor Capture(int role,string path=null){
        IntPtr live=Live(role);
        if(!string.IsNullOrEmpty(path)&&path.EndsWith(".ani",StringComparison.OrdinalIgnoreCase)){
            if(path.Length<4||path[1]!=':'||!Path.IsPathRooted(path)||new FileInfo(path).Length>64*1024*1024)
                throw new IOException("无法备份原方案的动画文件，已取消临时使用。");
            var raw=File.ReadAllBytes(path);
            if(raw.Length<12||BitConverter.ToUInt32(raw,0)!=0x46464952||BitConverter.ToUInt32(raw,8)!=0x4E4F4341||
                BitConverter.ToUInt32(raw,4)>raw.Length-8)
                throw new InvalidDataException("原指针动画文件不完整，已取消临时使用。");
            int pixels;
            var current=Appearance(live,out pixels);
            var candidate=new NativeCursor(raw,pixels);
            try{
                if(current.SequenceEqual(candidate.ImageBytes())&&Frame(live,1).SequenceEqual(Frame(candidate.handle,1)))
                    return candidate;
            }catch{candidate.Dispose();throw;}
            candidate.Dispose();
            // Another program may have temporarily replaced this role since
            // the registered file was written. Never swap in a stale animation.
            if(!Frame(live,0).SequenceEqual(Frame(live,1)))
                throw new IOException("原方案的动画和桌面指针不一致，已取消临时使用。");
        }
        return new NativeCursor(live);
    }
    static byte[] Frame(IntPtr cursor,int index){
        const int side=64;
        using(var b=new System.Drawing.Bitmap(side,side,System.Drawing.Imaging.PixelFormat.Format32bppRgb)){
            using(var g=System.Drawing.Graphics.FromImage(b)){
                g.Clear(System.Drawing.Color.DarkSlateGray);
                IntPtr dc=g.GetHdc();
                try{
                    if(!DrawIconEx(dc,0,0,cursor,side,side,index,IntPtr.Zero,3))
                        throw new IOException("无法读取指针动画。");
                }finally{g.ReleaseHdc(dc);}
            }
            var data=b.LockBits(new System.Drawing.Rectangle(0,0,side,side),System.Drawing.Imaging.ImageLockMode.ReadOnly,b.PixelFormat);
            try{
                var result=new byte[side*side*4];
                Marshal.Copy(data.Scan0,result,0,result.Length);return result;
            }finally{b.UnlockBits(data);}
        }
    }

    // Compare the live image and hotspot, since Windows may reuse a shared handle
    // even after another program has installed a different scheme.
    static byte[] Appearance(IntPtr h){int width;return Appearance(h,out width);}
    static byte[] Appearance(IntPtr h,out int width){
        IconInfo info;
        if(h==IntPtr.Zero||!GetIconInfo(h,out info))throw new IOException("无法读取系统指针外观。");
        try{
            using(var ms=new MemoryStream())using(var w=new BinaryWriter(ms)){
                w.Write(info.x);w.Write(info.y);
                IntPtr bitmap=info.color!=IntPtr.Zero?info.color:info.mask;
                BitmapInfo b;
                if(GetBitmapInfo(bitmap,Marshal.SizeOf(typeof(BitmapInfo)),out b)<=0)
                    throw new IOException("无法读取指针尺寸。");
                width=b.width;
                w.Write(b.width);w.Write(b.height);w.Write(b.bitsPerPixel);
                var pixels=new byte[checked(b.stride*b.height)];
                if(GetBitmapBits(bitmap,pixels.Length,pixels)!=pixels.Length)
                    throw new IOException("无法读取指针像素。");
                w.Write(pixels);return ms.ToArray();
            }
        }finally{
            if(info.color!=IntPtr.Zero)DeleteObject(info.color);
            if(info.mask!=IntPtr.Zero)DeleteObject(info.mask);
        }
    }
    public byte[] ImageBytes(){return Appearance(handle);}
    public static byte[] LiveBytes(int role){return Appearance(Live(role));}
#if QA
    // Test builds never link to SetSystemCursor. Install into an isolated array.
    internal static readonly NativeCursor[] TestDesktop=new NativeCursor[SetInfo.Role.Length];
    internal static int FailInstall=-1;
    public static byte[] TestFrame(int role,int frame){return Frame(Live(role),frame);}
    internal static void ClearTestDesktop(){
        for(int i=0;i<TestDesktop.Length;i++){
            if(TestDesktop[i]!=null)TestDesktop[i].Dispose();
            TestDesktop[i]=null;
        }
    }
#else
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool SetSystemCursor(IntPtr cursor,uint id);
#endif
    static readonly uint[] systemRoles={32512,32651,32650,32514,32515,32513,32631,32648,32646,32644,32643,32649,32645,32642,32516,32671};
    // Keep the snapshot intact until the OS has accepted a new private copy.
    public void InstallCopy(int role){
        using(var copy=Duplicate())copy.Install(role);
    }
    public void Install(int role){
#if QA
        if(FailInstall==role){FailInstall=-1;throw new Win32Exception(5);}
        var copy=Duplicate();
        if(TestDesktop[role]!=null)TestDesktop[role].Dispose();
        TestDesktop[role]=copy;
        Dispose();
#else
        // LoadImage without LR_SHARED gives us a private cursor. On success
        // SetSystemCursor takes ownership, so the safe handle must not free it.
        if(!SetSystemCursor(handle,systemRoles[role]))throw new Win32Exception(Marshal.GetLastWin32Error());
        SetHandleAsInvalid();
#endif
    }
    protected override bool ReleaseHandle(){return DestroyCursor(handle);}
#if QA
    public void Check(int size,System.Drawing.Graphics sheet,int x,int y,int expectedX,int expectedY){
        IconInfo info;
        if(!GetIconInfo(handle,out info))throw new Exception("GetIconInfo");
        try{
            using(var bmp=System.Drawing.Bitmap.FromHbitmap(info.color)){
                if(bmp.Width!=size||bmp.Height!=size||info.x!=expectedX||info.y!=expectedY)
                    throw new Exception("Loaded "+bmp.Width+" expected "+size+" @ "+info.x+","+info.y);
            }
        }finally{DeleteObject(info.color);DeleteObject(info.mask);}
        IntPtr dc=sheet.GetHdc();
        try{
            if(!DrawIconEx(dc,x,y,handle,size,size,0,IntPtr.Zero,3))throw new Exception("DrawIconEx");
        }finally{sheet.ReleaseHdc(dc);}
    }
#endif
}
// Only the moving pointer is adjusted. Artwork previews stay at their reference
// values so users can compare them against the pointer on their own display.
static class PointerTone {
    public static readonly string[] Labels={"原色","稍暗","较深","更深"};
    public static readonly byte[][] Tables={
        Curve(1,1),Curve(.86,1.07),Curve(.72,1.15),Curve(.54,1.22)
    };
    static byte[] Curve(double gain,double gamma){
        return Enumerable.Range(0,256).Select(c=>(byte)Math.Round(255*gain*Math.Pow(c/255.0,gamma))).ToArray();
    }
    public static byte[] Read(ZipArchiveEntry entry,int tone){
        byte[] data;
        using(var ms=new MemoryStream())using(var input=entry.Open()){
            input.CopyTo(ms);data=ms.ToArray();
        }
        if(tone==0)return data;
        var table=Tables[tone];
        // Our embedded CURs are 32-bit, straight BGRA. Leave the alpha, AND mask,
        // directory, and hotspots intact, including the 256px entry (size byte 0).
        for(int i=0;i<SetInfo.Sizes.Length;i++){
            int n=SetInfo.Sizes[i],start=BitConverter.ToInt32(data,18+i*16)+40;
            for(int p=start;p<start+4*n*n;p+=4){
                if(data[p+3]==0)continue;
                for(int c=p;c<p+3;c++)data[c]=table[data[c]];
            }
        }
        return data;
    }
}
sealed class Theme : IDisposable {
    public static readonly string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ChrysosCursors");
    readonly string cache=Path.Combine(Path.GetTempPath(),"ChrysosCursors-"+Guid.NewGuid().ToString("N"));
    readonly ZipArchive bundle;
    readonly Dictionary<string,Cursor> cursors=new Dictionary<string,Cursor>();
    readonly Dictionary<string,BitmapSource> images=new Dictionary<string,BitmapSource>();
    static Stream Resource(string name){
        return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
    }
    public static Stream Pack(){return Resource("pack.zip");}
    static BitmapImage Load(Stream source){
        var data=new MemoryStream();source.CopyTo(data);data.Position=0;
        var b=new BitmapImage();
        b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.StreamSource=data;b.EndInit();b.Freeze();
        return b;
    }
    public Theme(){
        try{
            try{Directory.CreateDirectory(cache);}
            catch(UnauthorizedAccessException){
                cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Temp",Path.GetFileName(cache));
                try{Directory.CreateDirectory(cache);}
                catch(UnauthorizedAccessException){
                    cache=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Path.GetFileName(cache));
                    Directory.CreateDirectory(cache);
                }
            }
            bundle=new ZipArchive(Pack(),ZipArchiveMode.Read);
            using(var s=Resource("art.zip"))using(var z=new ZipArchive(s,ZipArchiveMode.Read)){
                for(int k=0;k<SetInfo.Team;k++)using(var entry=z.GetEntry(SetInfo.Id[k]+".png").Open())
                    images[SetInfo.Id[k]]=Load(entry);
            }
            using(var s=Resource("sky.jpg"))images["sky"]=Load(s);
        }catch{Dispose();throw;}
    }
    public BitmapSource Portrait(int k){return images[SetInfo.Id[k]];}
    public BitmapSource Sky{get{return images["sky"];}}
    // Only extract sets the user actually previews. Never reuse another process's files.
    static string CachedName(int k,int i,int tone){
        string name=SetInfo.FileName(k,i);
        return tone==0?name:Path.ChangeExtension(name,tone+".cur");
    }
    public string PathOf(int k,int i,int tone=0){
        string path=Path.Combine(cache,CachedName(k,i,tone));
        if(!File.Exists(path)){
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var data=PointerTone.Read(bundle.GetEntry(SetInfo.FileName(k,i)),tone);
            using(var target=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                target.Write(data,0,data.Length);
        }
        return path;
    }
    public static void Export(Stream output,int tone){
        using(var source=Pack()){
            if(tone==0){source.CopyTo(output);return;}
            using(var z=new ZipArchive(source,ZipArchiveMode.Read))
            using(var result=new ZipArchive(output,ZipArchiveMode.Create,true)){
                foreach(var item in z.Entries){
                    var data=PointerTone.Read(item,tone);
                    using(var dest=result.CreateEntry(item.FullName).Open())dest.Write(data,0,data.Length);
                }
            }
        }
    }
    public BitmapSource Art(int k,int i){
        k=SetInfo.Owner(k,i);
        string key=SetInfo.FileName(k,i);
        if(!images.ContainsKey(key)){
            using(var r=new BinaryReader(File.OpenRead(PathOf(k,i)))){
                r.BaseStream.Position=18;
                int offset=r.ReadInt32();
                r.BaseStream.Position=offset+40;
                int n=SetInfo.Sizes[0];
                byte[] pixels=new byte[4*n*n];
                for(int j=n-1;j>=0;j--)if(r.Read(pixels,j*4*n,4*n)!=4*n)throw new InvalidDataException();
                var b=BitmapSource.Create(n,n,96,96,PixelFormats.Bgra32,null,pixels,n*4);
                b.Freeze();images[key]=b;
            }
        }
        return images[key];
    }
    public Cursor Get(int k,int i,int size,int tone=0){
        k=SetInfo.Owner(k,i);
        string key=CachedName(k,i,tone)+size;
        if(!cursors.ContainsKey(key))cursors[key]=CursorInteropHelper.Create(new NativeCursor(PathOf(k,i,tone),size));
        return cursors[key];
    }
    public void Dispose(){
        foreach(var c in cursors.Values)c.Dispose();
        if(bundle!=null)bundle.Dispose();
        try{
            if(!Directory.Exists(cache)||(File.GetAttributes(cache)&FileAttributes.ReparsePoint)!=0)return;
            for(int k=0;k<SetInfo.Id.Length;k++){
                var d=Path.Combine(cache,SetInfo.Id[k]);
                if(!Directory.Exists(d)||(File.GetAttributes(d)&FileAttributes.ReparsePoint)!=0)continue;
                for(int i=0;i<16;i++)for(int tone=0;tone<PointerTone.Labels.Length;tone++)
                    File.Delete(Path.Combine(cache,CachedName(k,i,tone)));
                if(!Directory.EnumerateFileSystemEntries(d).Any())Directory.Delete(d);
            }
            if(!Directory.EnumerateFileSystemEntries(cache).Any())Directory.Delete(cache);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
}
