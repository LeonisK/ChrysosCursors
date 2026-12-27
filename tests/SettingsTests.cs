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

    void TestSizeGuard(Theme theme){
        var original=File.ReadAllBytes(Backup);
        int n=DevicePixels(64);
        foreach(int tone in new[]{0,2}){
            ChangeActiveTone(tone);
            try{
                for(int i=0;i<16;i++)
                    NativeCursor.TestDesktop[i]=new NativeCursor(Target(2,i,64,Variants[tone]),n/2);
                using(var key=Registry.CurrentUser.OpenSubKey(reg,true)){
                    var before=Read(key);
                    key.SetValue("CursorBaseSize",32);
                    if(RepairSize(2,64))throw new Exception("User size overridden");
                    key.SetValue("CursorBaseSize",64);
                    if(RepairSize(1,64)||!RepairSize(2,64)||RepairSize(2,64))
                        throw new Exception("Size reset not repaired exactly once");
                    for(int i=0;i<16;i++){
                        using(var target=new NativeCursor(Target(2,i,64,Variants[tone]),n))
                            if(!NativeCursor.LiveBytes(i).SequenceEqual(target.ImageBytes()))throw new Exception("Role "+i);
                    }
                    // A temporary external cursor must survive a partial reset of the hand.
                    using(var other=new NativeCursor(theme.PathOf(5,0),n/2))other.Install(0);
                    var foreign=NativeCursor.LiveBytes(0);
                    using(var hand=new NativeCursor(Target(2,11,64,Variants[tone]),n/2))hand.Install(11);
                    if(!RepairSize(2,64)||NativeCursor.LiveWidth(11)!=n||!foreign.SequenceEqual(NativeCursor.LiveBytes(0))||
                       !original.SequenceEqual(File.ReadAllBytes(Backup))||!XNode.DeepEquals(before,Read(key)))
                        throw new Exception("Partial reset or foreign cursor");
                    using(var returned=new NativeCursor(Target(2,0,64,Variants[tone]),n/2))returned.Install(0);
                    if(!RepairSize(2,64)||NativeCursor.LiveWidth(0)!=n)throw new Exception("Delayed restore failed");
                }
            }finally{NativeCursor.ClearTestDesktop();}
        }
        ChangeActiveTone(0);
        Console.WriteLine("Full, partial and delayed resets, external cursor and both tones OK");
    }
    public void Test(Theme theme){
        if(!test)throw new InvalidOperationException();
        try{
            string ani=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Cursors","aero_working.ani");
            XElement snapshot;
            using(var key=Registry.CurrentUser.CreateSubKey(reg)){
                key.SetValue("Arrow",@"%SystemRoot%\Cursors\aero_arrow.cur",RegistryValueKind.ExpandString);
                key.SetValue("","原始方案");key.SetValue("CursorBaseSize",32);key.SetValue("Help","");key.SetValue("Person","custom-person.cur");
                if(File.Exists(ani))key.SetValue("AppStarting",ani);
                snapshot=Read(key);
            }
            CheckAccess();
            Registry.CurrentUser.DenyUpdates=true;
            try{Change(2,48);throw new Exception("Expected access denied");}catch(AccessDenied){}
            Studio.TestTemporary(theme,this,ani);
            using(var key=Registry.CurrentUser.OpenSubKey(reg))
                if(!XNode.DeepEquals(snapshot,Read(key))||CanRestore)throw new Exception("Temporary mode persisted state");
            Registry.CurrentUser.DenyUpdates=false;
            Console.WriteLine("Read-only session: denied persistent change and temporary handles OK");
            foreach(int z in scales)for(int k=0;k<SetInfo.Id.Length;k++){
                Change(k,z);
                int n;if(Current(out n)!=k||n!=z||!SizeMatches(z))throw new Exception("Test failed");
                if(z==64){
                    var saved=LoadBackup();
                    if(!ShouldKeepSize()||!XNode.DeepEquals(saved,LoadBackup()))
                        throw new Exception("Size guard not enabled");
                    using(var changed=Registry.CurrentUser.OpenSubKey(reg,true)){
                        changed.SetValue("CursorBaseSize",32);
                        if(ShouldKeepSize())throw new Exception("External size override");
                        changed.SetValue("CursorBaseSize",z);
                    }
                }
                using(var key=Registry.CurrentUser.OpenSubKey(reg))
                  for(int i=0;i<16;i++)if((string)key.GetValue(SetInfo.Role[i])!=Target(k,i,z))throw new Exception(SetInfo.Role[i]);
            }
            Change(-1,0);
            using(var key=Registry.CurrentUser.OpenSubKey(reg))if(!XNode.DeepEquals(snapshot,Read(key))||CanRestore)throw new Exception("Restore failed");
            try{ChangeActiveTone(2);throw new Exception("Foreign profile changed");}catch(IOException){}
            Change(2,64);
            TestSizeGuard(theme);
            var first=File.ReadAllBytes(Backup);
            foreach(int tone in new[]{1,2,3,0}){
                ChangeActiveTone(tone);
                int z,currentTone;
                if(Current(out z,out currentTone)!=2||z!=64||currentTone!=tone||
                   !File.ReadAllBytes(Backup).SequenceEqual(first))throw new Exception("Tone persistence");
                for(int i=0;i<16;i++){
                    var file=Target(2,i,64,Variants[tone]);
                    if(!File.ReadAllBytes(file).SequenceEqual(File.ReadAllBytes(theme.PathOf(2,i,tone))))
                        throw new Exception("Different preview and desktop");
                }
            }
            Change(-1,0);
            using(var key=Registry.CurrentUser.OpenSubKey(reg))
                if(!XNode.DeepEquals(snapshot,Read(key)))throw new Exception("Tone restore");
            Console.WriteLine("Four desktop tones, backup, non-owned scheme and restore OK");
            foreach(string rev in OlderRevisions){
                Change(0,64);
                using(var key=Registry.CurrentUser.OpenSubKey(reg,true)){
                    for(int i=0;i<16;i++)key.SetValue(SetInfo.Role[i],Target(0,i,64,rev),RegistryValueKind.ExpandString);
                    var active=Read(key);
                    int z;
                    if(Current(out z)>=0||EarlierSelection(out z)!=0||z!=64||
                       ShouldKeepSize()||!XNode.DeepEquals(active,Read(key)))throw new Exception("Upgrade changed desktop");
                    Change(0,64);
                    if(Current(out z)!=0||z!=64)throw new Exception("New artwork not selected");
                    Change(-1,0);
                    if(!XNode.DeepEquals(snapshot,Read(key))||CanRestore)throw new Exception("Upgrade lost original scheme");
                }
            }
            Console.WriteLine("Preview previous artwork selection, reapply and restore original OK");
            SimulateFailure=true;
            try{Change(0,64);throw new Exception("Failure not injected");}catch(IOException){}
            using(var key=Registry.CurrentUser.OpenSubKey(reg))if(!XNode.DeepEquals(snapshot,Read(key))||CanRestore)throw new Exception("Rollback failed");
            Change(0,64);
            using(var key=Registry.CurrentUser.OpenSubKey(reg,true)){
               key.SetValue("Hand","custom.cur");key.SetValue("CursorBaseSize",80);
            }
            Change(2,32);
            var note=Path.Combine(Top(64),SetInfo.Id[0],"keep-me.txt");File.WriteAllText(note,"my document");
            Uninstall();
            using(var key=Registry.CurrentUser.OpenSubKey(reg)){
              if((string)key.GetValue("Hand")!="custom.cur"||(int)key.GetValue("CursorBaseSize")!=80||CanRestore||
                 !Same(Field(snapshot,"Arrow"),Field(Read(key),"Arrow"))||!File.Exists(note)||File.Exists(Target(0,0)))throw new Exception("Selective restore failed");
            }
            Change(SetInfo.Team,48);
            using(var key=Registry.CurrentUser.OpenSubKey(reg,true)){
                foreach(var role in SetInfo.Role)key.SetValue(role,"alternate/"+role+".cur");
                key.SetValue("","Other theme");
                key.SetValue("CursorBaseSize",64);
                var external=Read(key);
                int dummy;if(Current(out dummy)>=0||ShouldKeepSize())throw new Exception("External theme taken over");
                Uninstall();
                if(!XNode.DeepEquals(external,Read(key)))throw new Exception("External theme damaged");
            }
            Console.WriteLine("Fault rollback, selective restore, switching to a foreign theme OK");
        }finally{if(Directory.Exists(root)){var note=Path.Combine(Top(64),SetInfo.Id[0],"keep-me.txt");File.Delete(note);Uninstall();}Registry.CurrentUser.DeleteSubKey(reg,false);}
    }
}
