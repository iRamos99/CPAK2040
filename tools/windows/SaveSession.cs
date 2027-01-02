using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

// Local NTFS replacement is atomic per file only. Recovery copies are
// independent of the replacement operation and survive an interrupted batch.
internal static class SaveSession
{
    sealed class Change
    {
        public string PathName, Temp, History;
        public byte[] Before, After;
        public void Check(byte[] expected)
        {
            OfflinePack.Local(PathName);
            PakFiles.Require(expected==null ? !File.Exists(PathName) : OfflinePack.Load(PathName,131072).SequenceEqual(expected),
                "File changed outside this session. Reopen "+PathName);
        }
    }
    internal static string Commit(Collection45 backup,IEnumerable<PackFile> all,Action<int> beforeReplace,string message="")
    {
        PakFiles.Require(!File.Exists(Journal.Pending),"Restart Pack Manager to review the interrupted transaction.");
        var files=all.ToArray();
        var dirty=files.Where(f=>f.Changed).ToArray();
        PakFiles.Require(dirty.Length>0,"There are no pending changes.");
        var managed=backup!=null && dirty.Any(f=>backup.Files.Contains(f));
        var changes=new List<Change>();
        if(managed)
        {
            PakFiles.Require(backup.Trusted && !Project.InHistory(backup.Folder),"Recovery mode is read-only.");
            var live=new Collection45(backup.Folder);
            PakFiles.Require(live.Trusted && (backup.Project==null ? live.Project==null :
                live.Project!=null && live.Project.Id==backup.Project.Id &&
                live.Project.Head.SequenceEqual(backup.Project.Head)),"Backup changed. Reopen it before saving.");
            var layout=backup.LayoutBytes();
            bool resizing=!layout.SequenceEqual(backup.Layout);
            if(resizing) PakFiles.Require(backup.Project!=null,"Layouts require a working project.");
            changes.Add(new Change { PathName=backup.LayoutPath, Before=backup.Layout, After=resizing?layout:null });
        }
        foreach(var f in files)
        {
            bool left=backup!=null && backup.Files.Contains(f);
            if(!f.Changed && !(left && managed)) continue;
            if(f.ContentChanged)
            {
                bool restoring=left && backup.Project!=null && ReferenceEquals(f.Current,f.VerifiedRestore);
                bool logical=left && backup.Project!=null && f.ProjectSlot;
                PakFiles.Require((restoring || (f.Problem==null && (f.Count>0 || (logical && f.Inactive)))) &&
                    (!f.Locked || restoring) && (logical || f.Original==null || f.Current.Length==f.Original.Length),
                    "Unsupported or locked file "+f.Name);
                string parent=Path.GetDirectoryName(f.PathName);
                if(!left) PakFiles.Require(!Desk.Managed(parent),"Managed folder is read-only on the right.");
                if(!restoring) for(int i=0;i<f.Count;i++) f.Read(i);
            }
            changes.Add(new Change { PathName=f.PathName,Before=f.Original,After=f.ContentChanged?f.Current:null });
        }
        byte[] manifest=null;
        if(managed)
        {
            manifest=backup.HashList();
            changes.Add(new Change { PathName=backup.ManifestPath,Before=backup.Manifest,After=manifest });
        }
        PakFiles.Require(changes.Select(c=>c.PathName).Distinct(StringComparer.OrdinalIgnoreCase).Count()==changes.Count,
            "Two edits refer to the same file.");
        var ids=new HashSet<string>();
        foreach(var c in changes) {
            c.Check(c.Before);
            if(c.Before!=null) PakFiles.Require(ids.Add(PakFiles.Identity(c.PathName)),"Multiple paths to the same file.");
        }
        byte[] pointer=null;
        if(managed && backup.Project!=null)
        {
            pointer=backup.Project.Prepare(backup,message);
            changes.Add(new Change { PathName=backup.Project.HeadPath, Before=backup.Project.Head,After=pointer });
        }
        string id=DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N");
        bool started=false;
        var installed=new Stack<Change>();
        var locations=new HashSet<string>();
        try
        {
            foreach(var c in changes)
            {
                string parent=Path.GetDirectoryName(c.PathName);
                string dir=Path.Combine(parent,".cpak-history",id);
                OfflinePack.Local(Path.GetDirectoryName(dir));
                Directory.CreateDirectory(dir);
                locations.Add(dir);
                c.History=Path.Combine(dir,Path.GetFileName(c.PathName));
                if(c.Before!=null) OfflinePack.Save(c.History,c.Before);
                if(c.After==null) continue;
                c.Temp=Path.Combine(parent,".cpak-"+Guid.NewGuid().ToString("N")+".tmp");
                OfflinePack.Save(c.Temp,c.After);
            }
            var writes=changes.Where(x=>x.After!=null).ToArray();
            Journal.Begin(writes.Select(c=>Journal.Entry(c.PathName,c.Before,c.After,c.History)));
            started=true;
            foreach(var c in writes)
            {
                if(beforeReplace!=null) beforeReplace(installed.Count);
                c.Check(c.Before);
                if(c.Before==null) File.Move(c.Temp,c.PathName);
                else File.Replace(c.Temp,c.PathName,null);
                installed.Push(c);
                c.Check(c.After);
            }
            foreach(var c in changes) c.Check(c.After??c.Before);
            if(managed) PakFiles.Require(new Collection45(backup.Folder).Trusted,"Final manifest verification failed.");
            Journal.Finish();
        }
        catch(Exception error)
        {
            var failures=new List<string>();
            foreach(var c in installed)
            {
                try {
                    c.Check(c.After);
                    if(c.Before==null) { File.Delete(c.PathName); continue; }
                    OfflinePack.Save(c.Temp,c.Before);
                    File.Replace(c.Temp,c.PathName,null);
                    c.Check(c.Before);
                } catch(Exception ex) { failures.Add(c.PathName+"   "+ex.Message); }
            }
            if(started && failures.Count==0) Journal.Finish();
            throw new IOException(error.Message+(failures.Count==0?"\r\nNo pending edits were retained on disk.":
                "\r\nRollback incomplete. Check these files before continuing.\r\n"+String.Join("\r\n",failures))+
                "\r\nRecovery folders\r\n"+String.Join("\r\n",locations),error);
        }
        finally
        {
            foreach(var c in changes.Where(x=>x.Temp!=null))
                try { File.Delete(c.Temp); } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        foreach(var f in dirty) { f.Original=f.Current; f.SavedLock=f.Locked; }
        if(managed) { backup.Manifest=manifest; backup.Layout=backup.LayoutBytes(); }
        if(pointer!=null) backup.Project.Head=pointer;
        return String.Join("\r\n",locations);
    }
}

internal sealed partial class Desk
{
    sealed class Step : Dictionary<PackFile,byte[]>
    {
        internal readonly Dictionary<PackFile,bool> Locks=new Dictionary<PackFile,bool>();
    }
    readonly Stack<Step> undo=new Stack<Step>();
    Button undoButton,saveButton;
    internal void Undo()
    {
        if(undo.Count==0) return;
        var step=undo.Pop();
        foreach(var setting in step.Locks) setting.Key.Locked=setting.Value;
        foreach(var change in step) {
            change.Key.Current=change.Value;
            if(change.Value==null) local.Remove(change.Key.PathName);
        }
        if(step.ContainsValue(null)) ShowDirectory();
        RefreshAll();
    }
    void SavePending()
    {
        string message;
        if(!AllFiles().Any(f=>f.Changed) || !Review(out message)) return;
#if CPAK_STUDIO
        int count=PendingCount;
        var project=Backup!=null && Backup.Files.Any(f=>f.Changed)?Backup.Project:null;
#endif
        string dirs;
        try { UseWaitCursor=true; dirs=CommitAll(message); }
        finally { UseWaitCursor=false; }
#if CPAK_STUDIO
        if(DeviceTheme!=null) {
            using(var dialog=new SaveConfirmation(this,count,project,dirs)) dialog.ShowDialog(this);
            return;
        }
#endif
        MessageBox.Show(this,"Saved and verified. Recovery copies are in\r\n"+dirs,Text);
    }
    internal int PendingCount { get { return AllFiles().Count(f=>f.Changed); } }
    internal string CommitAll(string message)
    {
        string dirs=SaveSession.Commit(Backup,AllFiles(),null,message);
        undo.Clear();
        RefreshAll();
        return dirs;
    }
    partial void Persistence()
    {
        undoButton=Add(toolbar,"Undo",Undo);
        saveButton=Add(toolbar,"Save changes",SavePending);
        Add(toolbar,"Discard",delegate {
            if(undo.Count>0 && Confirm("Discard all pending edits?")) {
                DiscardAll();
            }
        });
#if !CPAK_STUDIO
        KeyPreview=true;
        KeyDown+=delegate(object sender,KeyEventArgs e) {
            if(e.Control && (e.KeyCode==Keys.Z || e.KeyCode==Keys.S)) {
                e.SuppressKeyPress=true;
                if(e.KeyCode==Keys.Z) Undo(); else Run(SavePending);
            }
        };
#endif
        FormClosing+=delegate(object sender,FormClosingEventArgs e) {
            e.Cancel=true;
            Run(delegate { e.Cancel=!ResolvePending(); });
        };
    }
}
