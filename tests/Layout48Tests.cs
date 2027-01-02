using System;
using System.IO;
using System.Linq;
using System.Text;

internal static class Layout48Tests
{
    static void Check(bool pass,string why) { if(!pass) throw new Exception(why); }
    static void Reject(Action action)
    {
        try { action(); }
        catch(InvalidDataException) { return; }
        catch(IOException) { return; }
        throw new Exception("Expected offline layout operation to fail.");
    }
    static PakNote Note(int id,int pages)
    {
        byte[] entry=new byte[32];
        Encoding.ASCII.GetBytes("TEST01").CopyTo(entry,0);
        entry[7]=5;
        entry[8]=2;
        entry[16]=(byte)(26+id);
        return new PakNote(1,entry,Enumerable.Range(0,256*pages).Select(n=>(byte)(n/256+id)).ToArray());
    }
    static byte[] Single(int id,int pages)
    {
        return new OfflinePack("Test",PackFile.Format()).Insert(Note(id,pages));
    }
    static void Put(byte[] image,int pos,int n) { image[pos]=(byte)(n>>8); image[pos+1]=(byte)n; }
    internal static void VerifyGameImage(string path)
    {
        byte[] raw=OfflinePack.Load(path,2*PakFiles.Size);
        var pack=new OfflinePack("F03P01",raw);
        var note=pack.Notes.Single();
        Check(pack.Banks==2 && pack.Capacity-pack.Used==246,"64 KiB free pages");
        Check(note.Slot==1 && note.Game=="5048364E3031" && note.Pages==2,"Game-written directory");
        Check(note.Data.Take(256).All(b=>b==0x3a) && note.Data.Skip(256).All(b=>b==0xc5),
            "Game-written payload crossed the bank boundary");

        byte[] bad=(byte[])raw.Clone();
        bad[3*256+1]^=1;
        Reject(()=>new OfflinePack("Bad allocation mirror",bad));
        bad=(byte[])raw.Clone();
        Put(bad,256+254,0x201);
        OfflinePack.Mirror(bad,2);
        Reject(()=>new OfflinePack("Out-of-range bank link",bad));
        bad=(byte[])raw.Clone();
        bad[5*256+7]=0;
        Reject(()=>new OfflinePack("Invalid directory start",bad));
        Console.WriteLine("PASS game-written 64 KiB MPK, 246 free pages and malformed allocation/directory rejection");
    }

    static void Filesystem()
    {
        foreach(int banks in new[]{2,3}) {
            int capacity=banks*125-2;
            var empty=PackFile.Format(banks);
            var pack=new OfflinePack("F01P01",empty);
            Check(pack.Capacity==capacity,"Capacity");
            var note=Note(1,capacity);
            var raw=pack.Insert(note);
            var full=new OfflinePack("F01P01",raw);
            Check(full.Notes.Single().Data.SequenceEqual(note.Data),"Spanning payload");
            Check(full.Remove(note).SequenceEqual(empty),"Round trip");
            Reject(()=>full.Insert(Note(2,1)));
            // Check every table without using the production link decoder.
            for(int b=0;b<banks;b++) {
                int offset=256*(b+1), first=b==0?banks*2+3:1;
                var table=raw.Skip(offset).Take(256).ToArray();
                Check(table.SequenceEqual(raw.Skip(offset+256*banks).Take(256)) &&
                    table[1]==(byte)table.Skip(first*2).Sum(x=>(int)x),"Inode mirror and checksum");
                int end=b==banks-1?1:((b+1)<<8)+1;
                Check(table[254]*256+table[255]==end,"Bank boundary");
            }
            var bad=(byte[])raw.Clone();
            bad[512+8]^=1;
            Reject(()=>new OfflinePack("Bad mirror",bad));
            foreach(int invalid in new[]{0x100,0x301,0x180,5,0x101}) {
                bad=(byte[])raw.Clone();
                Put(bad,512+2,invalid);
                OfflinePack.Mirror(bad,banks);
                Reject(()=>new OfflinePack("Bad chain",bad));
            }
            int firstBankPages=128-(banks*2+3);
            var next=new OfflinePack("First",pack.Insert(Note(2,firstBankPages)));
            var extra=new OfflinePack("Next",next.Insert(Note(3,4)));
            Check(extra.Notes[1].Entry[6]==1 && extra.Notes[1].Entry[7]==1,"Directory in secondary bank");
            var exported=PakNote.DecodeFile(extra.Notes[1].Encode());
            var standard=new OfflinePack("Standard",PackFile.Format());
            Check(new OfflinePack("Copy",standard.Insert(exported)).Notes[0].Data.SequenceEqual(exported.Data),"Move back to standard");
        }
        Reject(()=>PackFile.Format(4));
    }
    internal static void Test()
    {
        Filesystem();
        string root=Path.GetFullPath(Path.Combine(".build","Layout48-"+Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(root);
        string path=Path.Combine(root,"Collection");
        var project=Project.Create(path,"Offline",null);
        for(int i=0;i<3;i++) project.Files[i].Current=Single(i,100);
        SaveSession.Commit(project,project.Files,null);
        var initial=project.Project.Head;
        var p09=project.Files[8].Current;
        using(var desk=new Desk()) {
            desk.Open(true,path);
            var folder=desk.Backup.Files.Take(9).ToArray();
            var plan=new OfflineLayout(folder);
            Reject(()=>plan.Merge(7));
            folder[4].Locked=true;
            Reject(()=>plan.Merge(0));
            folder[4].Locked=false;
            plan.Merge(0);
            plan.Merge(0);
            Reject(()=>plan.Merge(0));
            desk.StageLayout(plan);
            Reject(()=>desk.Backup.RequireStandard());
            Check(folder[0].Read(0).Used==300 && folder[6].Inactive && folder[7].Inactive,"96 KiB layout");
            desk.Undo();
            Check(!desk.Backup.Expanded && desk.PendingCount==0,"Undo");
            desk.StageLayout(plan);
            Reject(()=>SaveSession.Commit(desk.Backup,desk.Backup.Files,i=>{if(i==2) throw new IOException("Injected failure");}));
            var rolledBack=new Collection45(path);
            Check(rolledBack.Trusted && !rolledBack.Expanded && rolledBack.Project.Head.SequenceEqual(initial),"Atomic rollback");
            desk.CommitAll("Merge three");
            var expanded=new Collection45(path);
            Check(expanded.Trusted && expanded.Expanded && Encoding.ASCII.GetString(expanded.Layout).Contains("Masks=F9,"),"Persisted mask");
            Reject(()=>new PushPreview(null,expanded,root));
            Reject(()=>new BatchSender(null,expanded,root));
            var offlineFile=new PackFile(expanded.Files[0].PathName);
            Check(offlineFile.Count==1 && offlineFile.Read(0).Notes.Count==3,"Whole logical image on local pane");
            var locked=expanded.Files.Take(9).ToArray();
            locked[0].Locked=true;
            Reject(()=>new OfflineLayout(locked).Split(0));
            locked[0].Locked=false;
            var clone=Project.Create(Path.Combine(root,"Clone"),"Clone",expanded);
            Check(clone.Trusted && clone.Expanded && clone.Files[0].Read(0).Used==300,"Offline clone");
            var merged=expanded.Project.Head;
            desk.Open(true,path);
            var split=new OfflineLayout(desk.Backup.Files.Take(9).ToArray());
            split.Split(0);
            split.Split(0);
            desk.StageLayout(split);
            desk.CommitAll("Split back");
            var restored=new Collection45(path);
            Check(restored.Trusted && !restored.Expanded && restored.Files[8].Current.SequenceEqual(p09),"P09 unchanged");
            var notes=restored.Files.Take(3).SelectMany(f=>f.Read(0).Notes).ToList();
            for(int i=0;i<3;i++) Check(notes.Single(n=>n.Key==Note(i,100).Key).Data.SequenceEqual(Note(i,100).Data),"Split payload");
            desk.RestoreRevision(merged);
            desk.CommitAll("Restore layout");
            Check(new Collection45(path).Expanded,"Restored expanded layout");
            desk.RestoreRevision(initial);
            desk.CommitAll("Restore standard");
            Check(!new Collection45(path).Expanded,"Restored original layout");
            var src=desk.Backup.Files[0];
            string review=Desk.Consolidate(desk.Backup,src,0,0,"");
            Reject(()=>desk.StageMoves(src,0,0,"",review+"stale"));
            desk.StageMoves(src,0,0,"",review);
            Check(src.Read(0).Used==0 && desk.PendingCount==2,"Consolidate");
            desk.Undo();
            Check(src.Read(0).Used==100 && desk.PendingCount==0,"Consolidation undo");
            var two=new OfflineLayout(desk.Backup.Files.Take(9).ToArray());
            two.Merge(0);
            desk.StageLayout(two);
            var big=new OfflinePack("Test",PackFile.Format(2)).Insert(Note(4,124));
            desk.StageReplacement(big,"sample.mpk",s=>true);
            Reject(()=>new OfflineLayout(desk.Backup.Files.Take(9).ToArray()).Split(0));
            desk.DiscardAll();
            var duplicate=desk.Backup.Files[1];
            duplicate.Current=Single(0,1);
            Reject(()=>new OfflineLayout(desk.Backup.Files.Take(9).ToArray()).Merge(0));
            desk.DiscardAll();
            var secondary=new OfflineLayout(desk.Backup.Files.Take(9).ToArray());
            secondary.Merge(1);
            desk.StageLayout(secondary);
            var modified=desk.Backup.Files[1];
            modified.Current=modified.Read(0).Insert(Note(5,2));
            desk.CommitAll("Edit immediately after merge");
            Check(new Collection45(path).Files[1].Read(0).Used==202,"Same-session edits after resizing");
            var allowed=Note(0,100).Game+"=F01P02";
            var blocked=Desk.Consolidate(desk.Backup,src,0,0,allowed);
            Check(blocked.Contains("UNPLACED"),"Insufficient destination pages");
            Reject(()=>desk.StageMoves(src,0,0,allowed,blocked));
            desk.RestoreRevision(initial);
            desk.CommitAll("Back to baseline");
            Check(!desk.Backup.Expanded && desk.PendingCount==0,"Discard layout");
            File.WriteAllText(clone.LayoutPath,File.ReadAllText(clone.LayoutPath).Replace("F9","FF"));
            Check(!new Collection45(clone.Folder).Trusted,"Tampered layout");
        }
        Console.WriteLine("PASS offline 64/96 KiB, spanning notes, malformed links, merge/split, rollback, history, clone, consolidation, device guard");
    }
}
