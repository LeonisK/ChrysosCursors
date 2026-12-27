using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

// Exercise both UI paths with real Windows cursor handles in a private array.
// NativeCursor.Install is stubbed in the QA build, including during rollback.
partial class Studio {
    static byte[] SnapshotRole(int role){
        var bytes=NativeCursor.LiveBytes(role);
        if(role!=2)return bytes;
        return bytes.Concat(NativeCursor.TestFrame(2,1)).Concat(NativeCursor.TestFrame(2,4)).ToArray();
    }
    static byte[][] SnapshotRoles(){
        return Enumerable.Range(0,SetInfo.Role.Length).Select(SnapshotRole).ToArray();
    }
    static void AssertSame(byte[][] original,string step){
        for(int i=0;i<original.Length;i++)
            if(!original[i].SequenceEqual(SnapshotRole(i)))throw new Exception(step+": "+SetInfo.Role[i]);
    }
    public static void TestTemporary(Theme theme,Settings settings,string animation){
        // Take a copy of the live cursors, then isolate even the reads.
        try{
            for(int i=0;i<SetInfo.Role.Length;i++){
                var live=NativeCursor.LiveBytes(i);
                NativeCursor.TestDesktop[i]=NativeCursor.Capture(i);
                if(!live.SequenceEqual(NativeCursor.LiveBytes(i)))throw new Exception("Snapshot "+i);
            }
            if(File.Exists(animation)){
                NativeCursor.TestDesktop[2].Dispose();
                NativeCursor.TestDesktop[2]=new NativeCursor(animation,64);
                if(NativeCursor.TestFrame(2,0).SequenceEqual(NativeCursor.TestFrame(2,1)))
                    throw new Exception("Missing animation in test fixture");
                Console.WriteLine("Checking both animation and hotspot for AppStarting");
            }
            var original=SnapshotRoles();
            var view=new Studio(theme,settings);
            new WindowInteropHelper(view).EnsureHandle();
            view.SelectHero(8);
            view.UseTemporary();
            if(!settings.HasTemporary||!view.restore.IsEnabled)throw new Exception("No temporary theme");
            var art=view.large.Source;
            view.toneButtons[2].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(view.tempTone!=2||view.large.Source!=art||!settings.HasTemporary)throw new Exception("Temporary pointer tone");
            foreach(int size in SetInfo.Options)view.ChooseSize(size);
            view.SelectHero(2);view.UseTemporary();
            view.restore.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(settings.HasTemporary||view.restore.IsEnabled)throw new Exception("Restore click");
            AssertSame(original,"Restore after size and character change");
            view.SelectHero(8);view.UseTemporary();
            NativeCursor.FailInstall=4; // Closing must retry only the remaining role.
            view.Close();
            if(settings.HasTemporary)throw new Exception("Closing failed");
            AssertSame(original,"Close window");
            NativeCursor.FailInstall=6;
            try{settings.Temporary(theme,3,48);throw new Exception("Missing install error");}
            catch(System.ComponentModel.Win32Exception){}
            AssertSame(original,"Partial install rollback");
            settings.Temporary(theme,2,64);
            NativeCursor.FailInstall=7;
            try{settings.ResetTemporary();throw new Exception("Missing restore error");}
            catch(IOException){}
            if(!settings.HasTemporary)throw new Exception("Discarded backup");
            settings.ResetTemporary();
            AssertSame(original,"Retry");
            settings.Temporary(theme,3,32);
            using(var external=new NativeCursor(theme.PathOf(7,11),96)){
                original[11]=external.ImageBytes();external.Install(11);
            }
            settings.ResetTemporary();
            AssertSame(original,"Preserve third party change");
            Console.WriteLine("UI restore click, closing, rollback, retry, external cursor change OK");
        }finally{NativeCursor.ClearTestDesktop();}
    }
}
