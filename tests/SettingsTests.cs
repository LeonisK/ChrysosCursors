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
                    if(!RepairSize(k,z,32)||RepairSize(k,z,256)||RepairSize(k,z,0)||
                       RepairSize((k+1)%SetInfo.Id.Length,z,32)||!XNode.DeepEquals(saved,LoadBackup()))
                        throw new Exception("Size recovery failed");
                    using(var changed=Registry.CurrentUser.OpenSubKey(reg,true)){
                        changed.SetValue("CursorBaseSize",32);
                        if(RepairSize(k,z,32))throw new Exception("External size override");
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
                       RepairSize(0,64,32)||!XNode.DeepEquals(active,Read(key)))throw new Exception("Upgrade changed desktop");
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
                int dummy;if(Current(out dummy)>=0||RepairSize(SetInfo.Team,48,32))throw new Exception("External theme taken over");
                Uninstall();
                if(!XNode.DeepEquals(external,Read(key)))throw new Exception("External theme damaged");
            }
            Console.WriteLine("Fault rollback, selective restore, switching to a foreign theme OK");
        }finally{if(Directory.Exists(root)){var note=Path.Combine(Top(64),SetInfo.Id[0],"keep-me.txt");File.Delete(note);Uninstall();}Registry.CurrentUser.DeleteSubKey(reg,false);}
    }
}
