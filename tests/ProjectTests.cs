using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;

internal static class ProjectTests
{
    static void Check(bool condition,string label)
    {
        if(!condition) throw new Exception(label);
    }
    static void Reject(Action action,string label)
    {
        try { action(); }
        catch(IOException) { return; }
        catch(InvalidDataException) { return; }
        throw new Exception("Expected rejection: "+label);
    }
    static void Init(Control c)
    {
        GC.KeepAlive(c.Handle);
        foreach(Control child in c.Controls) Init(child);
    }
    static void Edit(Desk d, PackFile file,byte[] bytes)
    {
        d.Apply(new Dictionary<PackFile,byte[]> { {file,bytes} });
    }
    static void BulkFormat(string root,byte[] raw)
    {
        var erased=Enumerable.Repeat((byte)255,32768).ToArray();
        var damaged=(byte[])erased.Clone();
        damaged[32767]=0;
        var empty=PackFile.Format();
        string folder=PakFiles.Save(root,"Unformatted",0,45,i=>erased);
        var original=new Collection45(folder);
        var project=Project.Create(Path.Combine(root,"First use"),"First use",original);
        using(var d=new Desk()) {
            Init(d);
            d.Open(true,folder);
            Reject(()=>d.FormatUnformatted(text=>true),"raw capture");
            d.Open(true,project.Folder);
            d.FormatUnformatted(text=>false);
            Check(d.PendingCount==0,"cancel");
            d.FormatUnformatted(text=>text.Contains("45 unformatted") && text.Contains("F05P09"));
            Check(d.PendingCount==45 && d.Backup.Files.All(f=>f.Read(0).Notes.Count==0),"stage all");
            d.Undo();
            Check(d.PendingCount==0 && d.Backup.Files.All(f=>f.Current.SequenceEqual(erased)),"undo all");
            d.FormatUnformatted(text=>true);
            d.CommitAll("Initialize card");
            var saved=new Collection45(project.Folder);
            Check(saved.Trusted && saved.Files.All(f=>f.Read(0).Used==0) &&
                new Collection45(folder).Files.All(f=>f.Current.SequenceEqual(erased)),"save and preserve capture");
            Reject(()=>d.FormatUnformatted(text=>true),"already formatted");
            string mix=PakFiles.Save(root,"Mixed",0,45,i=>i==0?damaged:i==1?empty:i==2?raw:erased);
            var mixed=Project.Create(Path.Combine(root,"Existing"),"Existing",new Collection45(mix));
            d.Open(true,mixed.Folder);
            var files=d.Backup.Files;
            files[3].Locked=files[3].SavedLock=true;
            Edit(d,files[4],raw);
            d.FormatUnformatted(text=>true);
            Check(files.Take(4).All(f=>!f.Changed) && files[4].Current.SequenceEqual(raw) &&
                files.Skip(5).All(f=>f.Changed && f.Read(0).Used==0),"skip damaged, empty, occupied, locked and pending");
            d.Undo();
            Check(d.PendingCount==1 && files[4].Current.SequenceEqual(raw),"preserve earlier edits");
        }
        Console.WriteLine("PASS format 45, cancel, one-step undo, mixed eligibility, saved project and intact source");
    }

    internal static void Test(byte[] raw)
    {
        string root=Path.Combine(Path.GetFullPath(".build"),"projects-"+Guid.NewGuid().ToString("N"));
        string a=Path.Combine(root,"A"),b=Path.Combine(root,"B"), project=Path.Combine(root,"Project");
        Directory.CreateDirectory(a);
        Directory.CreateDirectory(b);
        new LocalPicker().Pick(IntPtr.Zero,a,true);
        BulkFormat(root,raw);
        var blank=Project.Create(project,"Offline",null);
        Check(blank.Trusted && blank.Project!=null && blank.Files.Count==45 && blank.Files.All(f=>f.Read(0).Used==0 && f.Read(0).Notes.Count==0),"create 45 formatted packs");
        string source=Path.Combine(a,"source.mpk"), bundle=Path.Combine(b,"player.mpk");
        string fresh=Path.Combine(b,"new.mpk");
        OfflinePack.Save(source,raw);
        var original=Enumerable.Range(0,4).SelectMany(i=>PackFile.Format()).ToArray();
        OfflinePack.Save(bundle,original);
        byte[] first=blank.Project.Head,second;
        using(var d=new Desk())
        {
            Init(d);
            d.Open(true,project);
            d.Navigate(source);
            var r=d.RightPane;
            var f=r.File;
            var staged=Desk.Simulate(r,d.LeftPane,f.Read(0).Notes.ToArray(),true,n=>DialogResult.Cancel);
            d.Apply(staged);
            d.Navigate(b);
            var container=r.File;
            var updated=container.Replace(2,raw,original);
            Edit(d,container,updated);
            d.Navigate(source.ToUpperInvariant());
            Check(ReferenceEquals(r.File,f) && f.Read(0).Used==0 && d.PendingCount==3,"shared cross-folder state");
            d.Undo();
            Check(!container.Changed && d.PendingCount==2,"undo hidden edit");
            d.NewLocal(fresh);
            Check(!File.Exists(fresh) && d.PendingCount==3,"staged creation");
            d.DiscardAll();
            Check(!File.Exists(fresh) && !f.Changed && d.PendingCount==0 &&
                File.ReadAllBytes(source).SequenceEqual(raw),"discard");
            d.Navigate(source);
            d.Apply(Desk.Simulate(r,d.LeftPane,r.File.Read(0).Notes.ToArray(),true,n=>DialogResult.Cancel));
            d.Navigate(bundle);
            Edit(d,r.File,updated);
            d.NewLocal(fresh);
            File.WriteAllBytes(source,PackFile.Format());
            Reject(()=>d.CommitAll("stale"),"stale hidden file");
            File.WriteAllBytes(source,raw);
            Check(d.PendingCount==4,"failed save retained edits");
            d.CommitAll("Moved note");
            Check(File.Exists(fresh) && File.ReadAllBytes(bundle).SequenceEqual(updated) &&
                new PackFile(source).Read(0).Used==0 && d.PendingCount==0,"commit hidden files");
            second=d.Backup.Project.Head;
            Check(d.Backup.Project.Read(second).Parent.SequenceEqual(first),"first parent");
            Edit(d,d.Backup.Files[1],raw);
            d.Apply(new Dictionary<PackFile,byte[]>(),new Dictionary<PackFile,bool>{{d.Backup.Files[2],true}});
            d.CommitAll("Second pack");
            Check(new Collection45(project).Files[2].Locked,"saved lock");
            var third=d.Backup.Project.Head;
            Directory.Move(a,Path.Combine(root,"A-removed"));
            Directory.Move(b,Path.Combine(root,"B-removed"));
            d.RestoreRevision(first);
            Check(d.PendingCount==3 && !d.Backup.Files[2].Locked,"stage full revision");
            d.Undo();
            Check(d.PendingCount==0,"undo restore");
            d.RestoreRevision(first);
            d.CommitAll("Restore first");
            Check(d.Backup.Project.Read(d.Backup.Project.Head).Parent.SequenceEqual(third),"append restore");
            Check(d.Backup.Project.Read(second).Snapshot.Files[0].Read(0).Used>0,"past revision retained");
            d.RestoreRevision(second);
            d.CommitAll("Return to second");
            Check(new Collection45(project).Trusted,"final project integrity");
        }
        var reloaded=new Collection45(project);
        var clone=Project.Create(Path.Combine(root,"Clone"),"Independent",reloaded);
        Check(clone.Project.Id!=reloaded.Project.Id && clone.Manifest.SequenceEqual(reloaded.Manifest) &&
            clone.Project.Read(clone.Project.Head).Parent==null,"independent clone");
        clone.Files[2].Current=raw;
        byte[] head=clone.Project.Head;
        Reject(()=>SaveSession.Commit(clone,clone.Files,i=>{if(i==2) throw new IOException("injected");}),"publication");
        Check(new Collection45(clone.Folder).Project.Head.SequenceEqual(head),"rollback HEAD");
        var old=blank.Project.Read(first).Snapshot;
        File.WriteAllBytes(old.Files[0].PathName,raw);
        Reject(()=>reloaded.Project.Read(first),"damaged history");
        var recovery=Path.Combine(root,"recovery.mpk");
        var work=Path.Combine(root,"work.mpk");
        OfflinePack.Save(work,raw);
        OfflinePack.Save(recovery,raw);
        var changed=PackFile.Format();
        string record=Journal.Entry(work,raw,changed,recovery);
        Journal.Begin(new[]{record});
        Reject(()=>Journal.Resolve(false),"incomplete record");
        File.WriteAllBytes(work,changed);
        Journal.Resolve(true);
        Check(File.ReadAllBytes(work).SequenceEqual(raw) && !File.Exists(Journal.Pending),"interrupted rollback");
        Journal.Begin(new[]{record});
        File.WriteAllBytes(work,changed);
        Journal.Resolve(false);
        Check(File.ReadAllBytes(work).SequenceEqual(changed),"completed save verification");
        // Exercise independent replacements across volumes when the host
        // workspace and temporary files are on different fixed disks.
        string temp=Path.GetTempPath();
        if(new DriveInfo(Path.GetPathRoot(temp)).DriveType==DriveType.Fixed &&
            !String.Equals(Path.GetPathRoot(root),Path.GetPathRoot(temp),StringComparison.OrdinalIgnoreCase))
        {
            string dir=Path.Combine(temp,"CPAK-test-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string remote=Path.Combine(dir,"pack.mpk");
            OfflinePack.Save(remote,raw);
            var one=new PackFile(work);
            var two=new PackFile(remote);
            one.Current=raw;
            two.Current=changed;
            var batch=new[]{one,two};
            Reject(()=>SaveSession.Commit(null,batch,i=>{if(i==1) throw new IOException("injected");}),"two volumes");
            Check(File.ReadAllBytes(work).SequenceEqual(changed) &&
                  File.ReadAllBytes(remote).SequenceEqual(raw),"cross-volume rollback");
            SaveSession.Commit(null,batch,null);
            Check(File.ReadAllBytes(work).SequenceEqual(raw) &&
                  File.ReadAllBytes(remote).SequenceEqual(changed),"cross-volume save");
            string histories=Path.Combine(dir,".cpak-history");
            foreach(string d in Directory.GetDirectories(histories))
            {
                File.Delete(Path.Combine(d,"pack.mpk"));
                Directory.Delete(d);
            }
            Directory.Delete(histories);
            File.Delete(remote);
            Directory.Delete(dir);
            Console.WriteLine("PASS two fixed volumes, interrupted replacement and verified save");
        }
        else Console.WriteLine("NOT RUN second fixed volume unavailable");
        Console.WriteLine("PASS hidden folders, discard/undo, new file, stale guard, revisions, disconnected externals, clone, recovery");
    }
}
