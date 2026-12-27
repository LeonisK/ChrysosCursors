using System;
using System.IO;
using System.Linq;
using System.Threading;

// A temporary session never calls SystemParametersInfo or writes the registry.
// Rollback uses the same per-role API that successfully applied each cursor.
partial class Settings {
    const string ApplyMutex="Local\\ChrysosCursorsApply";
    readonly NativeCursor[] originals=new NativeCursor[SetInfo.Role.Length];
    readonly byte[][] applied=new byte[SetInfo.Role.Length][];
    Mutex session;
    public bool HasTemporary {get{return session!=null;}}

    void BeginTemporary(){
        if(session!=null)return;
        var guard=new Mutex(false,ApplyMutex);
        try{
            try{if(!guard.WaitOne(0))throw new IOException("另一个窗口正在使用或更换指针。");}
            catch(AbandonedMutexException){}
            session=guard;
        }catch{guard.Dispose();throw;}
    }
    void ReleaseRole(int role){
        if(originals[role]!=null)originals[role].Dispose();
        originals[role]=null;applied[role]=null;
    }
    public void ResetTemporary(){
        if(!HasTemporary)return;
        Exception failure=null;
        for(int i=0;i<originals.Length;i++){
            if(originals[i]==null)continue;
            try{
                // Leave any cursor changed by the user or another program alone.
                if(applied[i]!=null && applied[i].SequenceEqual(NativeCursor.LiveBytes(i)))
                    originals[i].InstallCopy(i);
                ReleaseRole(i);
            }catch(Exception e){
                // Keep the original alive for a retry. Restore the other roles now.
                if(failure==null)failure=e;
            }
        }
        if(failure!=null)throw new IOException("部分指针尚未恢复，请再点一次“恢复原指针”。"+failure.Message,failure);
        session.ReleaseMutex();session.Dispose();session=null;
    }
    public void Temporary(Theme theme,int hero,int size,int tone=0){
        if(hero<0||hero>=SetInfo.Id.Length||!scales.Contains(size))throw new ArgumentOutOfRangeException();
        var next=new NativeCursor[originals.Length];
        BeginTemporary();
        try{
            // Capture everything before the first change. On a size/hero switch,
            // retain the first snapshot unless the live cursor was changed outside.
            int px=DevicePixels(size);
            var files=CursorFiles();
            for(int i=0;i<next.Length;i++){
                next[i]=new NativeCursor(theme.PathOf(hero,i,tone),px);
                if(applied[i]!=null&&!applied[i].SequenceEqual(NativeCursor.LiveBytes(i)))ReleaseRole(i);
                if(originals[i]==null)originals[i]=NativeCursor.Capture(i,files[i]);
            }
            for(int i=0;i<next.Length;i++){
                var stamp=next[i].ImageBytes();
                next[i].Install(i);
                applied[i]=stamp;
                // Some devices convert the bitmap on install.
                applied[i]=NativeCursor.LiveBytes(i);
            }
        }catch{
            ResetTemporary();
            throw;
        }finally{
            foreach(var h in next)if(h!=null)h.Dispose();
        }
    }
}
