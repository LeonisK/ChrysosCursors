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
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool SetSystemCursor(IntPtr cursor,uint id);
    static readonly uint[] systemRoles={32512,32651,32650,32514,32515,32513,32631,32648,32646,32644,32643,32649,32645,32642,32516,32671};
    public void Install(int role){
        // LoadImage without LR_SHARED gives us a private cursor. On success
        // SetSystemCursor takes ownership, so the safe handle must not free it.
        if(!SetSystemCursor(handle,systemRoles[role]))throw new Win32Exception(Marshal.GetLastWin32Error());
        SetHandleAsInvalid();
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
    public string PathOf(int k,int i){
        string name=SetInfo.FileName(k,i),path=Path.Combine(cache,name);
        if(!File.Exists(path)){
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using(var src=bundle.GetEntry(name).Open())
            using(var target=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))src.CopyTo(target);
        }
        return path;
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
    public Cursor Get(int k,int i,int size){
        k=SetInfo.Owner(k,i);
        string key=SetInfo.FileName(k,i)+size;
        if(!cursors.ContainsKey(key))cursors[key]=CursorInteropHelper.Create(new NativeCursor(PathOf(k,i),size));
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
                for(int i=0;i<16;i++)File.Delete(Path.Combine(cache,SetInfo.FileName(k,i)));
                if(!Directory.EnumerateFileSystemEntries(d).Any())Directory.Delete(d);
            }
            if(!Directory.EnumerateFileSystemEntries(cache).Any())Directory.Delete(cache);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
}
