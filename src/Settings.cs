using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;
#if QA
using Registry = MockRegistry;
using RegistryKey = MockRegistry.Key;
#endif
using System.Xml.Linq;
using System.Threading;

partial class Settings {
    const string keyPath=@"Control Panel\Cursors";
    static readonly string[] roles=SetInfo.Role.Concat(new[]{"Person"}).ToArray();
    static readonly string[] keys=roles.Concat(new[]{"","Scheme Source","CursorBaseSize"}).ToArray();
    readonly string root,reg;
    #if QA
    readonly bool test;
    #endif
    string Backup{get{return Path.Combine(root,"previous.xml");}}
    public bool CanRestore{get{return File.Exists(Backup);}}
    public Settings(){
        root=Theme.Home;reg=keyPath;
    }
#if QA
    public Settings(string folder){
        test=true;root=folder;reg=@"Software\ChrysosCursorsTest\"+Path.GetFileName(root);
    }
    public bool SimulateFailure;
#endif
#if !QA
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool SystemParametersInfo(uint action,uint param,IntPtr value,uint options);
#endif
    [DllImport("user32.dll")]static extern uint GetDpiForSystem();
    [DllImport("user32.dll")]static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    static int DevicePixels(int size){
        // A command-line adjustment may run before WPF establishes DPI awareness.
        uint dpi=96;
        try{
            IntPtr old=SetThreadDpiAwarenessContext(new IntPtr(-4));
            try{dpi=GetDpiForSystem();}
            finally{if(old!=IntPtr.Zero)SetThreadDpiAwarenessContext(old);}
        }catch(EntryPointNotFoundException){}
        return Math.Min(256,Math.Max(32,(int)Math.Round(size*dpi/96.0)));
    }
    void Refresh(XElement to){
#if QA
        if(SimulateFailure){SimulateFailure=false;throw new IOException("Test refresh failure");}
#else
        if(!SystemParametersInfo(0x57,0,IntPtr.Zero,2))throw new Win32Exception(Marshal.GetLastWin32Error());
        // Windows can normalize a freshly loaded scheme to the existing system
        // cursor canvas. Install a correctly sized private handle for each role.
        int z;
        if(!int.TryParse(Field(to,"CursorBaseSize").Value,out z)||!scales.Contains(z))return;
        int n=DevicePixels(z);
        for(int i=0;i<16;i++){
            var file=Field(to,roles[i]).Value;
            if(!Variants.Any(v=>Enumerable.Range(0,SetInfo.Id.Length).Any(k=>string.Equals(file,Target(k,i,z,v),StringComparison.OrdinalIgnoreCase))))continue;
            using(var h=new NativeCursor(file,n))h.Install(i);
        }
#endif
    }
    static XElement Row(string name,object v,RegistryValueKind kind){
        var r=new XElement("value",new XAttribute("name",name));
        if(v!=null){
            if(kind!=RegistryValueKind.String&&kind!=RegistryValueKind.ExpandString&&kind!=RegistryValueKind.DWord)
                throw new InvalidDataException("当前鼠标设置的格式无法备份。");
            r.SetAttributeValue("type",kind.ToString());r.Value=v.ToString();
        }
        return r;
    }
    XElement Read(RegistryKey key){
        var xml=new XElement("cursors");
        foreach(string name in keys){
            object v=key.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
            xml.Add(Row(name,v,v==null?RegistryValueKind.Unknown:key.GetValueKind(name)));
        }
        return xml;
    }
    static XElement Field(XElement doc,string name){
        return doc.Elements("value").Single(r=>(string)r.Attribute("name")==name);
    }
    static bool Same(XElement a,XElement b){
        return (string)a.Attribute("type")== (string)b.Attribute("type") && a.Value==b.Value;
    }
    static void Validate(XElement doc){
        if(doc.Name!="cursors"||!doc.Elements().Select(r=>(string)r.Attribute("name")).SequenceEqual(keys))
            throw new InvalidDataException("指针备份不完整，请保留备份并通过 Windows 鼠标属性检查方案。");
        foreach(var r in doc.Elements()){
            string t=(string)r.Attribute("type");int dummy;
            if(r.Name!="value"||r.HasElements||r.Value.Length>32768||
               !(t=="String"||t=="ExpandString"||(t==null&&r.Value=="")||(t=="DWord"&&int.TryParse(r.Value,out dummy))))
                throw new InvalidDataException("指针备份的内容异常，已取消更改。");
        }
    }
    static void Write(RegistryKey key,XElement before,XElement after){
        Validate(after);
        foreach(var row in after.Elements("value")){
            string name=(string)row.Attribute("name"),type=(string)row.Attribute("type");
            if(Same(Field(before,name),row))continue;
            if(type==null)key.DeleteValue(name,false);
            else{
                var kind=(RegistryValueKind)Enum.Parse(typeof(RegistryValueKind),type);
                key.SetValue(name,kind==RegistryValueKind.DWord?(object)int.Parse(row.Value):row.Value,kind);
            }
        }
        key.Flush();
    }
    static void Plain(string path){
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("主题目录包含重定向链接，已停止操作。");
    }
    XElement LoadBackup(){
        Plain(root);Plain(Backup);
        var opts=new System.Xml.XmlReaderSettings{DtdProcessing=System.Xml.DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=1024*1024};
        using(var reader=System.Xml.XmlReader.Create(Backup,opts)){
            var b=XElement.Load(reader);Validate(b);return b;
        }
    }
    void SaveBackup(XElement snapshot){
        Validate(snapshot);
        string temp=Path.Combine(root,"backup-"+Guid.NewGuid().ToString("N")+".tmp");
        try{
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                snapshot.Save(file);file.Flush(true);
            }
            if(CanRestore){Plain(Backup);File.Replace(temp,Backup,null);}
            else File.Move(temp,Backup);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    static readonly int[] scales=SetInfo.Options;
    // New artwork uses a new directory. Do not overwrite a file that may be
    // selected by Windows or edited by the user in a previous release.
    const string Revision="v4";
    static readonly string[] Variants={Revision,"v5a","v5b","v5c"};
    static readonly string[] OlderRevisions={"v3","v2","v1"};
    string Top(int size,string revision=Revision){return Path.Combine(root,revision+(size==32?"S":size==48?"M":""));}
    string Target(int k,int i,int size=64,string revision=Revision){
        return Path.GetFullPath(Path.Combine(Top(size,revision),SetInfo.FileName(k,Math.Min(i,15))));
    }
    bool Owned(string path){
        return path!=null&&scales.Any(z=>OlderRevisions.Concat(Variants).Any(r=>
            path.StartsWith(Top(z,r)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)));
    }
    string[] CursorFiles(){
        using(var key=Registry.CurrentUser.OpenSubKey(reg)){
            return SetInfo.Role.Select(r=>key==null?null:key.GetValue(r) as string).ToArray();
        }
    }
    int Match(string[] files,string revision,out int size){
        size=48;
        foreach(int z in scales)for(int k=0;k<SetInfo.Id.Length;k++){
            if(!files.Select((file,i)=>string.Equals(file,Target(k,i,z,revision),StringComparison.OrdinalIgnoreCase)).All(v=>v))continue;
            size=z;return k;
        }
        return -1;
    }
    public int Current(out int size){int tone;return Current(out size,out tone);}
    public int Current(out int size,out int tone){
        var files=CursorFiles();
        for(tone=0;tone<Variants.Length;tone++){
            int k=Match(files,Variants[tone],out size);
            if(k>=0)return k;
        }
        tone=0;size=48;return -1;
    }
    // Preselect an older pack for preview only. Upgrading never changes the desktop.
    public int EarlierSelection(out int size){
        var files=CursorFiles();
        foreach(var revision in OlderRevisions){
            int k=Match(files,revision,out size);
            if(k>=0)return k;
        }
        size=48;return -1;
    }
    public bool SizeMatches(int z){
        using(var key=Registry.CurrentUser.OpenSubKey(reg)){
            return key!=null&&object.Equals(key.GetValue("CursorBaseSize",32),z);
        }
    }
    public bool ShouldKeepSize(){
        int size;
        return CanRestore&&Current(out size)>=0&&size>32&&SizeMatches(size);
    }
    // Computer Use may temporarily replace the system cursors and then reload
    // the correct files on a smaller canvas. Only touch an exact smaller copy of
    // our own cursor. Do not replace the temporary pointer or another program's.
    public bool RepairSize(int hero,int size){
        int pixels=DevicePixels(size);
        if(hero<0||size<=32||!CanRestore)return false;
        bool smaller=false;
        for(int i=0;i<SetInfo.Role.Length;i++){
            int w=NativeCursor.LiveWidth(i);
            if(w>0&&w<pixels){smaller=true;break;}
        }
        if(!smaller)return false;
        bool repaired=false;
        Locked(()=>{
            int activeSize,tone;
            if(Current(out activeSize,out tone)!=hero||activeSize!=size||!SizeMatches(size))return;
            if((string)LoadBackup().Attribute("appliedSize")!=size.ToString())return;
            for(int i=0;i<SetInfo.Role.Length;i++){
                int w=NativeCursor.LiveWidth(i);
                if(w<=0||w>=pixels)continue;
                string file=Target(hero,i,size,Variants[tone]);
                using(var candidate=new NativeCursor(file,w)){
                    var expected=candidate.ImageBytes();
                    if(!expected.SequenceEqual(NativeCursor.LiveBytes(i)))continue;
                    using(var cursor=new NativeCursor(file,pixels)){
                        if(!expected.SequenceEqual(NativeCursor.LiveBytes(i)))continue;
                        cursor.Install(i);
                        repaired=true;
                    }
                }
            }
        });
        return repaired;
    }
    static string Title(int k){return "逐火 · "+SetInfo.Name[k];}
    XElement Scheme(int k,int size,XElement before,int tone){
        var x=new XElement("cursors");
        for(int i=0;i<16;i++)x.Add(Row(roles[i],Target(k,i,size,Variants[tone]),RegistryValueKind.ExpandString));
        x.Add(new XElement(Field(before,"Person")));
        x.Add(Row("",Title(k),RegistryValueKind.String));
        x.Add(Row("Scheme Source",1,RegistryValueKind.DWord));
        x.Add(Row("CursorBaseSize",size,RegistryValueKind.DWord));return x;
    }
    // Restore only fields still in use. Never undo an unrelated theme selected later.
    XElement Merge(XElement current,XElement backup){
        var result=new XElement(current);
        bool active=roles.Any(r=>Owned(Field(current,r).Value));
        bool ownName=Enumerable.Range(0,SetInfo.Id.Length).Any(k=>Field(current,"").Value==Title(k));
        foreach(string name in keys){
            var cur=Field(current,name);
            bool replace=roles.Contains(name)?Owned(cur.Value):(active&&ownName);
            if(name=="Scheme Source")replace=replace&&cur.Value=="1";
            if(name=="CursorBaseSize")replace=active && cur.Value==(string)backup.Attribute("appliedSize");
            if(replace)Field(result,name).ReplaceWith(new XElement(Field(backup,name)));
        }
        return result;
    }
    void Prepare(int k,int size,int tone){
        string revision=Variants[tone];
        if(k<0||k>=SetInfo.Id.Length||!scales.Contains(size))throw new ArgumentOutOfRangeException();
        foreach(string d in new[]{root,Top(size,revision),Path.GetDirectoryName(Target(k,0,size,revision))}){
            Directory.CreateDirectory(d);Plain(d);
        }
        using(var zip=new ZipArchive(Theme.Pack(),ZipArchiveMode.Read))
        for(int i=0;i<16;i++){
            string path=Target(k,i,size,revision);
            var data=PointerTone.Read(zip.GetEntry(SetInfo.FileName(k,i)),tone);
            if(File.Exists(path)){
                Plain(path);
                if(new FileInfo(path).Length!=data.Length||!File.ReadAllBytes(path).SequenceEqual(data))
                    throw new IOException("发现内容不同的同名指针文件。为保护原文件，已取消应用。");
            }else {
                string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                try{
                    using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        file.Write(data,0,data.Length);file.Flush(true);
                    }
                    File.Move(temp,path);
                }finally{if(File.Exists(temp))File.Delete(temp);}
            }
            using(var check=new NativeCursor(path,size)){}
        }
    }
    void Locked(Action action){
        using(var mutex=new Mutex(false,ApplyMutex)){
            try{if(!mutex.WaitOne(0))throw new IOException("另一个窗口正在更换指针。");}catch(AbandonedMutexException){}
            try{action();}finally{mutex.ReleaseMutex();}
        }
    }
    public void Change(int k,int size,int tone=0){
        Locked(()=>ChangeCore(k,size,tone));
    }
    // Only adjust a complete active profile. Never touch a foreign or mixed scheme.
    public void ChangeActiveTone(int tone){
        Locked(()=>{
            int size,oldTone;
            int k=Current(out size,out oldTone);
            if(k<0||!CanRestore||!SizeMatches(size)||tone<0||tone>=Variants.Length)
                throw new IOException("当前桌面未使用完整的逐火指针方案。");
            if(oldTone!=tone)ChangeCore(k,size,tone);
        });
    }
    public sealed class AccessDenied : IOException {
        public AccessDenied(Exception inner):base("当前窗口无法写入 Windows 指针设置。",inner){}
    }
    RegistryKey OpenCursorKey(){
        try{
            // Updating existing values does not require creating subkeys or changing permissions.
            return Registry.CurrentUser.OpenSubKey(reg,RegistryKeyPermissionCheck.ReadWriteSubTree,
                System.Security.AccessControl.RegistryRights.QueryValues|System.Security.AccessControl.RegistryRights.SetValue);
        }catch(System.Security.SecurityException e){throw new AccessDenied(e);}
         catch(UnauthorizedAccessException e){throw new AccessDenied(e);}
    }
    public void CheckAccess(){
        using(var key=OpenCursorKey()){
            if(key==null)throw new IOException("找不到 Windows 指针设置。");
            Validate(Read(key));
        }
    }
    void ChangeCore(int k,int size,int tone=0){
        using(var key=OpenCursorKey()){
            if(key==null)throw new IOException("未找到当前用户的指针设置。");
            var before=Read(key);
            var old=CanRestore?LoadBackup():null;
            if(old==null&&(k<0||roles.Any(r=>Owned(Field(before,r).Value))))
                throw new IOException("找不到原指针备份，请先在 Windows 鼠标属性中选择可用的方案。");
            var original=old==null?new XElement(before):Merge(before,old);
            if(k<0&&!roles.Any(name=>Owned(Field(before,name).Value))){
                File.Delete(Backup);return;
            }
            var after=k<0?original:Scheme(k,size,before,tone);
            if(k>=0){
                Prepare(k,size,tone);
                original.SetAttributeValue("appliedSize",size);
                SaveBackup(original);
            }
            try{
                Write(key,before,after);
                Refresh(after);
                var actual=Read(key);
                if(keys.Any(name=>!Same(Field(actual,name),Field(after,name))))
                    throw new IOException("Windows 未保存完整的指针方案。");
            }catch{
                Write(key,Read(key),before);
                Refresh(before);
                if(k>=0){if(old==null)File.Delete(Backup);else SaveBackup(old);}
                throw;
            }
            if(k<0)File.Delete(Backup);
        }
    }
    public void Uninstall(){
        if(!Directory.Exists(root))return;
        Locked(()=>{
            Plain(root);
            if(CanRestore)ChangeCore(-1,0);
            using(var key=Registry.CurrentUser.OpenSubKey(reg)){
                if(key==null||roles.Any(r=>Owned(key.GetValue(r) as string)))return;
            }
            // Delete only byte-identical resources. Keep every foreign or modified file.
            foreach(int z in scales)for(int tone=0;tone<Variants.Length;tone++){
            string revision=Variants[tone],top=Top(z,revision);
            if(Directory.Exists(top)){
                Plain(top);
                using(var zip=new ZipArchive(Theme.Pack(),ZipArchiveMode.Read)){
                    for(int k=0;k<SetInfo.Id.Length;k++){
                        var folder=Path.GetDirectoryName(Target(k,0,z,revision));
                        if(!Directory.Exists(folder))continue;
                        Plain(folder);
                        for(int i=0;i<16;i++){
                            var path=Target(k,i,z,revision);if(!File.Exists(path))continue;
                            Plain(path);var entry=zip.GetEntry(SetInfo.FileName(k,i));
                            if(new FileInfo(path).Length!=entry.Length)continue;
                            if(PointerTone.Read(entry,tone).SequenceEqual(File.ReadAllBytes(path)))File.Delete(path);
                        }
                        if(!Directory.EnumerateFileSystemEntries(folder).Any())Directory.Delete(folder);
                    }
                }
                if(!Directory.EnumerateFileSystemEntries(top).Any())Directory.Delete(top);
            }
            }
            if(!Directory.EnumerateFileSystemEntries(root).Any())Directory.Delete(root);
        });
    }
}
