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
            PakFiles.Require(OfflinePack.Load(PathName,131072).SequenceEqual(expected),
                "File changed outside this session. Reopen "+PathName);
        }
    }
    internal static string Commit(Collection45 backup,IEnumerable<PackFile> all,Action<int> beforeReplace)
    {
        var files=all.ToArray();
        var dirty=files.Where(f=>f.Changed).ToArray();
        PakFiles.Require(dirty.Length>0,"There are no pending changes.");
        var managed=backup!=null && dirty.Any(f=>backup.Files.Contains(f));
        var changes=new List<Change>();
        if(managed)
        {
            PakFiles.Require(backup.Trusted,"Recovery mode is read-only.");
            PakFiles.Require(new Collection45(backup.Folder).Trusted,"Backup changed. Reopen it before saving.");
            changes.Add(new Change { PathName=backup.LayoutPath, Before=backup.Layout });
        }
        foreach(var f in files)
        {
            bool left=backup!=null && backup.Files.Contains(f);
            if(!f.Changed && !(left && managed)) continue;
            if(f.Changed)
            {
                PakFiles.Require(f.Problem==null && f.Count>0 && !f.Locked && f.Current.Length==f.Original.Length,
                    "Unsupported or locked file "+f.Name);
                string parent=Path.GetDirectoryName(f.PathName);
                if(!left) PakFiles.Require(!File.Exists(Path.Combine(parent,"LAYOUT.txt")) &&
                    !File.Exists(Path.Combine(parent,"SHA256SUMS.txt")),"Managed folder is read-only on the right.");
                for(int i=0;i<f.Count;i++) f.Read(i);
            }
            changes.Add(new Change { PathName=f.PathName,Before=f.Original,After=f.Changed?f.Current:null });
        }
        byte[] manifest=null;
        if(managed)
        {
            manifest=backup.HashList();
            changes.Add(new Change { PathName=backup.ManifestPath,Before=backup.Manifest,After=manifest });
        }
        PakFiles.Require(changes.Select(c=>c.PathName).Distinct(StringComparer.OrdinalIgnoreCase).Count()==changes.Count,
            "Two edits refer to the same file.");
        foreach(var c in changes) c.Check(c.Before);
        string id=DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N");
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
                OfflinePack.Save(c.History,c.Before);
                if(c.After==null) continue;
                c.Temp=Path.Combine(parent,".cpak-"+Guid.NewGuid().ToString("N")+".tmp");
                OfflinePack.Save(c.Temp,c.After);
            }
            foreach(var c in changes.Where(x=>x.After!=null))
            {
                if(beforeReplace!=null) beforeReplace(installed.Count);
                c.Check(c.Before);
                File.Replace(c.Temp,c.PathName,null);
                installed.Push(c);
                c.Check(c.After);
            }
            foreach(var c in changes) c.Check(c.After??c.Before);
            if(managed) PakFiles.Require(new Collection45(backup.Folder).Trusted,"Final manifest verification failed.");
        }
        catch(Exception error)
        {
            var failures=new List<string>();
            foreach(var c in installed)
            {
                try {
                    c.Check(c.After);
                    OfflinePack.Save(c.Temp,c.Before);
                    File.Replace(c.Temp,c.PathName,null);
                    c.Check(c.Before);
                } catch(Exception ex) { failures.Add(c.PathName+"   "+ex.Message); }
            }
            throw new IOException(error.Message+(failures.Count==0?"\r\nNo pending edits were retained on disk.":
                "\r\nRollback incomplete. Check these files before continuing.\r\n"+String.Join("\r\n",failures))+
                "\r\nRecovery folders\r\n"+String.Join("\r\n",locations),error);
        }
        finally
        {
            foreach(var c in changes.Where(x=>x.Temp!=null))
                try { File.Delete(c.Temp); } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        foreach(var f in dirty) f.Original=f.Current;
        if(managed) backup.Manifest=manifest;
        return String.Join("\r\n",locations);
    }
}

internal sealed partial class Desk
{
    readonly Stack<Dictionary<PackFile,byte[]>> undo=new Stack<Dictionary<PackFile,byte[]>>();
    Button undoButton,saveButton;
    internal void Undo()
    {
        if(undo.Count==0) return;
        foreach(var change in undo.Pop()) change.Key.Current=change.Value;
        RefreshAll();
    }
    void SavePending()
    {
        var list=AllFiles().Where(f=>f.Changed).Select(f=>f.PathName).ToArray();
        if(list.Length==0) return;
        if(!Confirm("Replace these local files after saving verified recovery copies?\r\n\r\n"+
            String.Join("\r\n",list)+"\r\n\r\nManaged hashes will be updated. The Pico is unchanged.")) return;
        string dirs;
        try { UseWaitCursor=true; dirs=SaveSession.Commit(Backup,AllFiles(),null); }
        finally { UseWaitCursor=false; }
        undo.Clear();
        RefreshAll();
        MessageBox.Show(this,"Saved and verified. Recovery copies are in\r\n"+dirs,Text);
    }
    partial void Persistence()
    {
        undoButton=Add(toolbar,"Undo",Undo);
        saveButton=Add(toolbar,"Save changes",SavePending);
        Add(toolbar,"Discard",delegate {
            if(undo.Count>0 && Confirm("Discard all pending edits?")) {
                foreach(var f in AllFiles()) f.Current=f.Original;
                undo.Clear();
                RefreshAll();
            }
        });
        KeyPreview=true;
        KeyDown+=delegate(object sender,KeyEventArgs e) {
            if(e.Control && (e.KeyCode==Keys.Z || e.KeyCode==Keys.S)) {
                e.SuppressKeyPress=true;
                if(e.KeyCode==Keys.Z) Undo(); else Run(SavePending);
            }
        };
        FormClosing+=delegate(object sender,FormClosingEventArgs e) {
            if(AllFiles().Any(f=>f.Changed) && !Confirm("Close and discard all unsaved edits?")) e.Cancel=true;
        };
    }
}
