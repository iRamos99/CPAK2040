using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

// A successful FSCTL_LOCK_VOLUME remains in force until the handle closes.
// Never force a dismount or retry a write when Windows refuses the lock.
internal static class Unified
{
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint CM_Locate_DevNodeW(out uint node,string id,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint CM_Request_Device_EjectW(uint node,out int veto,System.Text.StringBuilder name,uint length,uint flags);

    // Match the composite parent serial from main.c, never a drive letter,
    // interface, hub or the first device with a matching VID/PID.
    internal static string EjectId(CardSnapshot card)
    {
        PakFiles.Require(card.Unified && !card.PendingBatch,
            "Eject requires an idle unified Pico. Check pending recovery in Manage device.");
        return @"USB\VID_CAFE&PID_4006\CPAK"+card.Board+"U";
    }
    internal static uint EjectTarget(CardSnapshot card)
    {
        uint node;
        PakFiles.Require(CM_Locate_DevNodeW(out node,EjectId(card),0)==0,
            "Cannot identify the connected Pico. No eject request was sent.");
        using(var hid=new BatchHid()) card.CheckSession(hid.Read());
        return node;
    }
    internal sealed class EjectFailure : IOException
    {
        internal readonly string Details;
        internal EjectFailure(string message,string details) : base(message) { Details=details; }
    }
    internal static void CheckEject(uint result,int veto,string name)
    {
        if(result==0) return;
        string reason=result==0x17 && (veto==4 || veto==5 || veto==6) ?
            "The Pico is in use. Close any files or applications using it, then try ejecting again." :
            "Windows could not eject the Pico. Keep it connected and try Safely Remove Hardware in Windows.";
        throw new EjectFailure(reason,"Windows status 0x"+result.ToString("X")+", veto "+veto+
            (String.IsNullOrWhiteSpace(name)?"":" ("+name+")"));
    }
    internal static void Eject()
    {
        uint node=EjectTarget(CardSnapshot.Capture());
        // All disk and HID handles must be closed before PnP asks for removal.
        int veto;
        var name=new System.Text.StringBuilder(260);
        uint result=CM_Request_Device_EjectW(node,out veto,name,260,0);
        CheckEject(result,veto,name.ToString());
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr security,uint mode,uint flags,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool DeviceIoControl(SafeFileHandle handle,uint control,IntPtr input,uint inputSize,
        IntPtr output,uint outputSize,out uint returned,IntPtr overlap);

    internal static IDisposable Lock(CardSnapshot card)
    {
        if(!card.Unified) return null;
        string root=card.Root;
        PakFiles.Require(root!=null && root.Length==3 && PakFiles.CheckMaintenance(root),"Unified volume unavailable.");
        var handle=CreateFileW(@"\\.\"+root.Substring(0,2),0x80000000,3,IntPtr.Zero,3,0,IntPtr.Zero);
        uint returned;
        if(handle.IsInvalid || !DeviceIoControl(handle,0x00090018,IntPtr.Zero,0,IntPtr.Zero,0,out returned,IntPtr.Zero)) {
            int error=Marshal.GetLastWin32Error();
            handle.Dispose();
            throw new IOException("Windows could not lock the read-only Pico volume (error "+error+
                "). Close open files and Explorer windows. No batch was sent.");
        }
        return handle;
    }

    internal static async Task<CardSnapshot> Reconnect(CardSnapshot before,Collection45 expected)
    {
        for(int attempt=0;attempt<24;attempt++) {
            await Task.Delay(attempt==0?2000:750);
            CardSnapshot next;
            try { next=await Task.Run((Func<CardSnapshot>)CardSnapshot.Capture); }
            catch(IOException) { continue; }
            catch(InvalidDataException) { continue; }
            if(next.Session==before.Session) continue;
            before.CheckReconnect(next,expected);
            return next;
        }
        throw new IOException("Fresh device session unavailable. Verification pending. Reconnect and use Verify project. Do not repeat the push.");
    }
}

internal sealed partial class Desk
{
    internal static void CheckSingleTarget(CardSnapshot card,Collection45 project,int index)
    {
        PakFiles.Require(card.Unified && !card.PendingBatch && index>=0 && index<PakFiles.Count &&
            !project.Files[index].Locked && card.Differences(project).SequenceEqual(new[]{project.Files[index].Name}),
            "Restore requires exactly one changed, unlocked pack on the same unified Pico.");
    }

    internal void RestoreOnePack()
    {
        PakFiles.Require(Backup!=null && Backup.Trusted && Backup.Project!=null && PendingCount==0,
            "Open a paired project and save or discard pending edits first.");
        Writable(LeftPane);
        var target=LeftPane.File;
        int index=Backup.Files.IndexOf(target);
        using(var picker=new OpenFileDialog {Filter="Controller Pak (*.mpk)|*.mpk",Title="Restore "+target.Name}) {
            if(picker.ShowDialog(this)!=DialogResult.OK) return;
            PakFiles.Require(String.Equals(Path.GetExtension(picker.FileName),".mpk",StringComparison.OrdinalIgnoreCase),
                "Choose an MPK file.");
            var bytes=OfflinePack.Load(picker.FileName);
            PakFiles.Require(bytes.Length==PakFiles.Size && !bytes.SequenceEqual(target.Current),
                "Choose a different 32 KiB image.");
            var pairing=Pairing.Load(Backup.Project);
            var card=CardSnapshot.Capture();
            PakFiles.Require(card.Unified && !card.PendingBatch && pairing!=null && pairing.Board==card.Board &&
                pairing.Verified==System.Text.Encoding.ASCII.GetString(Backup.Project.Head) &&
                card.Differences(Backup).Length==0,"Verify a matching paired project before restoring one MPK.");
            if(!Confirm("Replace "+target.Name+" in the local project with "+picker.FileName+
                "?\r\n\r\n"+Project.Diff(target.Current,bytes)+
                "\r\nCurrent SHA-256   "+PakFiles.Hash(target.Current)+"\r\nNew SHA-256   "+PakFiles.Hash(bytes)+
                "\r\n\r\nSave this revision to continue. Physical writing requires a separate confirmation.")) return;
            target.VerifiedRestore=bytes;
            Stage(target,bytes);
            SavePending();
            if(PendingCount!=0 || !target.Current.SequenceEqual(bytes)) return;
            using(var window=new MaintenanceWindow(this,Backup,false,index)) window.ShowDialog(this);
        }
    }
}
