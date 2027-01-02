using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal static class OfflineTests
{
    static void Check(bool ok)
    {
        if (!ok) throw new Exception("Offline test failed.");
    }

    static void Reject(Action action)
    {
        try { action(); }
        catch (IOException) { return; }
        catch (InvalidDataException) { return; }
        throw new Exception("Unsafe offline operation succeeded.");
    }

    static void Initialize(Control control)
    {
        GC.KeepAlive(control.Handle);
        foreach(Control child in control.Controls) Initialize(child);
    }

    static void EmulatorCheck(string root)
    {
        string temp=Path.Combine(Path.GetFullPath(".build"),"Phase42-"+Guid.NewGuid().ToString("N"));
        string local=Path.Combine(temp,"Emulator");
        Directory.CreateDirectory(local);
        string snapshot=PakFiles.Save(temp,"CPAK2040",0,45,i=>PackFile.Format());
        var originals=Directory.GetFiles(root,"*.z64.mpk").ToDictionary(x=>x,x=>OfflinePack.Load(x,131072));
        foreach(var pair in originals)
        {
            string copy=Path.Combine(local,Path.GetFileName(pair.Key));
            OfflinePack.Save(copy,pair.Value);
            var bundle=new PackFile(copy);
            Check(bundle.Count==4 && bundle.Problem==null);
            for(int i=0;i<4;i++) Check(bundle.Read(i).Notes.All(n=>PakNote.DecodeFile(n.Encode()).Data.SequenceEqual(n.Data)));
        }
        var doom=Path.Combine(local,"Doom 64 (USA).z64.mpk");
        var force=Path.Combine(local,"Fighting Force 64 (USA).z64.mpk");
        using(var desk=new Desk())
        {
            Initialize(desk);
            desk.Open(true,snapshot);
            desk.Open(false,local);
            var left=desk.LeftPane;
            var right=desk.RightPane;
            var src=new PackFile(doom);
            var other=new PackFile(force);
            var doomNote=src.Read(0).Notes.Single();
            var forceNote=other.Read(0).Notes.Single();
            Check(doomNote.Title=="DOOM 64" && forceNote.Title=="FIGHTING FORCE");
            foreach(var file in new[]{src,other})
            {
                right.File=file;
                var offer=Desk.Simulate(right,left,file.Read(0).Notes.ToArray(),false,n=>DialogResult.Cancel);
                desk.Apply(offer);
                desk.Undo();
                Check(left.File.Read(0).Notes.Count==(file==src?0:1));
                desk.Apply(offer);
            }
            var review=Project.Diff(new byte[32768],left.File.Current);
            Check(review.Contains("Check") && review.Contains("2 notes") && review.Contains("DOOM 64") && review.Contains("FIGHTING FORCE"));
            Check(left.File.Read(0).Used==3 && left.Notes.Items.Count==2);
            SaveSession.Commit(desk.Backup,desk.Backup.Files,null);
            var verified=new Collection45(snapshot);
            Check(verified.Trusted && verified.Files[0].Read(0).Notes.Count==2);
            // Move both notes to the fourth embedded filesystem in a private
            // duplicate. Keep the generated test backup intact for UI checks.
            var sandbox=new Collection45(PakFiles.Save(temp,"MoveTest",0,45,i=>verified.Files[i].Current));
            var origin=new Side {File=sandbox.Files[0]};
            right.Index=3;
            var before=other.Original;
            var pairMove=Desk.Simulate(origin,right,origin.File.Read(0).Notes.ToArray(),true,n=>DialogResult.Cancel);
            foreach(var edit in pairMove) edit.Key.Current=edit.Value;
            var files=sandbox.Files.Concat(new[]{other});
            Reject(()=>SaveSession.Commit(sandbox,files,i=>{if(i==2) throw new IOException("Simulated failure");}));
            Check(File.ReadAllBytes(force).SequenceEqual(before) && new Collection45(sandbox.Folder).Trusted);
            SaveSession.Commit(sandbox,files,null);
            var result=new PackFile(force);
            Check(result.Count==4 && result.Current.Take(98304).SequenceEqual(before.Take(98304)));
            foreach(var n in new[]{doomNote,forceNote})
                Check(result.Read(3).Notes.Single(t=>t.Key==n.Key).Data.SequenceEqual(n.Data));
            Check(new Collection45(sandbox.Folder).Files[0].Read(0).Used==0);
        }
        Check(originals.All(pair=>File.ReadAllBytes(pair.Key).SequenceEqual(pair.Value)));
        Console.WriteLine("PASS "+originals.Count+" bundles, two real notes, undo, bidirectional transfers, rollback, verified saves and unchanged inputs");
        Console.WriteLine(snapshot);
        Console.WriteLine(local);
    }

    [STAThread]
    static void Main(string[] args)
    {
        Journal.Folder=Path.Combine(Path.GetFullPath(".build"),"journal-"+Guid.NewGuid().ToString("N"));
        if(args.Length==2 && args[0]=="--capture") {
            try { MaintenanceTests.Live(args[1]); }
            catch(Exception e) { Console.Error.WriteLine(e); Environment.Exit(1); }
            return;
        }
        if(args.Length==2 && args[0]=="--emulators") { EmulatorCheck(args[1]); return; }
        if(args.Length==2 && args[0]=="--phase6-image") { Layout48Tests.VerifyGameImage(args[1]); return; }
        if (args.Length==3)
        {
            byte[] original=OfflinePack.Load(args[0]);
            var pack=new OfflinePack("MemPack1",original);
            var note=PakNote.DecodeFile(OfflinePack.Load(args[1]));
            var output=pack.Insert(note);
            OfflinePack.Save(args[2],output);
            var imported=new OfflinePack("Copy",OfflinePack.Load(args[2]));
            Check(imported.Notes.Last().Encode().SequenceEqual(note.Encode()));
            Check(original.SequenceEqual(OfflinePack.Load(args[0])));
            Console.WriteLine("PASS external copy, import and exact re-export");
            return;
        }
        byte[] blank=new byte[32768];
        byte[] id={255,255,255,255,5,26,95,19,0,0,0,0,0,0,0,0,255,255,255,255,255,255,255,255,255,255,1,255,102,37,153,205};
        foreach(int pos in new[]{32,96,128,192}) id.CopyTo(blank,pos);
        for(int pos=256;pos<=512;pos+=256)
        {
            blank[pos+1]=113;
            for(int i=5;i<128;i++) blank[pos+2*i+1]=3;
        }
        string folder=PakFiles.Save(Path.GetFullPath(".build"),"DeskTest",0,45,i=>blank);
        var backup=new Collection45(folder);
        Check(backup.Trusted && backup.Files.Count==45);
        var folder1=backup.Files.Take(9).ToArray();
        Check(Desk.CheckGroup(folder1,4,4).Contains("498 pages"));
        Reject(()=>Desk.CheckGroup(folder1,5,4));
        Reject(()=>Desk.CheckGroup(folder1,0,5));
        folder1[1].Locked=true;
        Reject(()=>Desk.CheckGroup(folder1,0,2));
        Check(Desk.Consolidate(backup,folder1[0],0,0,"").Contains("F01P02 locked"));
        Reject(()=>Desk.Consolidate(backup,folder1[8],0,0,""));
        folder1[1].Locked=false;
        string member=backup.Files[0].PathName;
        byte[] formatted=PackFile.Format();
        var erasedForReview=Enumerable.Repeat((byte)255,32768).ToArray();
        Check(Project.Diff(erasedForReview,formatted)=="Blank -> Formatted, empty");
        Check(Project.Diff(formatted,erasedForReview)=="Formatted, empty -> Blank");
        Check(new OfflinePack("New",formatted).Notes.Count==0);
        byte[] bundle=Enumerable.Range(0,4).SelectMany(i=>PackFile.Format()).ToArray();
        File.WriteAllBytes(member,bundle);
        var container=new PackFile(member);
        Check(container.Count==4 && container.Problem==null);
        byte[] replaced=container.Replace(2,formatted,bundle);
        Check(replaced.Take(65536).SequenceEqual(bundle.Take(65536)) &&
            replaced.Skip(98304).SequenceEqual(bundle.Skip(98304)));
        bundle[32]^=1;
        File.WriteAllBytes(member,bundle);
        Check(new PackFile(member).Problem!=null);
        File.WriteAllBytes(member,Enumerable.Repeat((byte)255,32768).ToArray());
        OfflinePack parsed;
        Check(new PackFile(member).Describe(0,out parsed)=="Erased");
        File.WriteAllBytes(member,blank);
        File.WriteAllText(backup.ManifestPath,"bad");
        Check(!new Collection45(folder).Trusted);
        File.WriteAllBytes(backup.ManifestPath,backup.Manifest);
        File.WriteAllText(backup.LayoutPath,"bad");
        Check(!new Collection45(folder).Trusted);
        File.WriteAllBytes(backup.LayoutPath,backup.Layout);
        using(var desk=new Desk())
        {
            desk.Open(true,folder);
            Check(desk.Backup.Trusted && desk.LeftPane.File.Name=="F01P01");
        }
        backup.Files[0].Current=PackFile.Format();
        backup.Files[44].Current=PackFile.Format();
        File.WriteAllBytes(member,formatted);
        Reject(()=>SaveSession.Commit(backup,backup.Files,null));
        Check(File.ReadAllBytes(member).SequenceEqual(formatted));
        File.WriteAllBytes(member,blank);
        Reject(()=>SaveSession.Commit(backup,backup.Files,i=> {if(i==2) throw new IOException("Injected failure");}));
        Check(new Collection45(folder).Trusted && File.ReadAllBytes(member).SequenceEqual(blank));
        string history=SaveSession.Commit(backup,backup.Files,null);
        Check(new Collection45(history).Trusted && new Collection45(folder).Trusted);
        Check(!backup.Files[0].Changed && File.ReadAllBytes(member).SequenceEqual(backup.Files[0].Current));
        string historyRoot=Path.Combine(folder,".cpak-history");
        foreach(string d in Directory.GetDirectories(historyRoot)) {
            foreach(string path in Directory.GetFiles(d)) File.Delete(path);
            Directory.Delete(d);
        }
        Directory.Delete(historyRoot);
        foreach(var file in backup.Files) File.Delete(file.PathName);
        File.Delete(backup.ManifestPath);
        File.Delete(backup.LayoutPath);
        Directory.Delete(folder);
        var empty=new OfflinePack("F01P02",blank);
        var protectedPack=new OfflinePack("F01P09",blank);
        var other=new OfflinePack("F02P01",blank);
        byte[] entry=new byte[32];
        new byte[]{78,90,90,69,48,49,0,9,2,3,0,0,26,0,0,0,26,27,28,16}.CopyTo(entry,0);
        var note1=new PakNote(3,entry,Enumerable.Range(0,768).Select(i=>(byte)(i/256+1)).ToArray());
        var raw=empty.Insert(note1);
        try { ProjectTests.Test(raw); MaintenanceTests.Test(); Layout48Tests.Test(); } catch(Exception e) { Console.Error.WriteLine(e); Environment.Exit(1); }
        var source=new OfflinePack("F01P01",raw);
        Check(source.Used==3 && source.Notes[0].Title=="ABC0.A");
        Check(source.Notes[0].Encode().SequenceEqual(note1.Encode()));
        var left=new Side {File=new PackFile("F01P01.MPK",raw)};
        var right=new Side {File=new PackFile("right.mpk",blank)};
        var unformatted=new Side {File=new PackFile("raw.mpk",erasedForReview)};
        var damaged=new Side {File=new PackFile("bad.mpk",new byte[32768])};
        Reject(()=>Desk.Simulate(left,damaged,source.Notes.ToArray(),false,n=>DialogResult.Cancel,true));
        Reject(()=>Desk.Simulate(left,right,source.Notes.ToArray(),false,n=>DialogResult.Cancel,true));
        var initialized=Desk.Simulate(null,unformatted,source.Notes.ToArray(),false,n=>DialogResult.Cancel,true);
        Check(new OfflinePack("initialized",initialized[unformatted.File]).Notes.Count==1 &&
            unformatted.File.Current.All(b=>b==255));
        var moving=Desk.Simulate(left,right,source.Notes.ToArray(),true,n=>DialogResult.Cancel);
        Check(new OfflinePack("source",moving[left.File]).Used==0);
        Check(new OfflinePack("dest",moving[right.File]).Used==3);
        Check(left.File.Read(0).Used==3 && right.File.Read(0).Used==0);
        right.File.Current=moving[right.File];
        foreach(var result in new[]{DialogResult.No,DialogResult.Cancel})
            Check(Desk.Simulate(right,left,new[]{note1},true,n=>result).Count==0);
        Check(Desk.Simulate(right,left,new[]{note1},true,n=>DialogResult.Yes).Count==2);
        byte[] anotherHeader=(byte[])entry.Clone();
        anotherHeader[19]=34;
        var another=new PakNote(2,anotherHeader,new byte[256]);
        var combined=source.Insert(another);
        right.File.Current=combined;
        Check(Desk.Simulate(right,left,new[]{another,note1},true,n=>DialogResult.Cancel).Count==0);
        var partialMove=Desk.Simulate(right,left,new[]{another,note1},true,n=>DialogResult.No);
        Check(new OfflinePack("source",partialMove[right.File]).Notes.Single().Key==note1.Key);
        Check(new OfflinePack("target",partialMove[left.File]).Notes.Count==2);
        var large=new PakNote(2,anotherHeader,new byte[121*256]);
        Reject(()=>Desk.Simulate(null,left,new[]{large},false,n=>DialogResult.Cancel));
        Check(left.File.Current.SequenceEqual(raw) && right.File.Current.SequenceEqual(combined));
        var encoded=note1.Encode();
        encoded[80]^=1;
        Reject(()=>PakNote.DecodeFile(encoded));
        Reject(()=>source.Insert(note1));
        var targets=new[]{source,empty,protectedPack,other};
        Check(source.Preview(targets,120,15,"").Contains("-> F01P02"));
        Check(source.Preview(targets,121,0,"").Contains("UNPLACED"));
        Check(source.Preview(targets,0,16,"").Contains("UNPLACED"));
        Check(source.Preview(targets,0,0,note1.Game+"=F01P03").Contains("compatibility"));
        Check(source.Preview(new[]{other,protectedPack},0,0,"").Contains("UNPLACED"));
        Reject(()=>protectedPack.Preview(targets,0,0,""));
        foreach(int pos in new[]{32,257,520,774,776})
        {
            byte[] corrupt=(byte[])raw.Clone();
            corrupt[pos]^=2;
            Reject(()=>new OfflinePack("Bad",corrupt));
        }
        var full=new OfflinePack("Full",empty.Insert(new PakNote(1,entry,new byte[123*256])));
        var filled=empty;
        for(int i=0;i<16;i++)
        {
            byte[] next=(byte[])entry.Clone();
            next[19]=(byte)(17+i);
            var extra=new PakNote(0,next,new byte[256]);
            Reject(()=>full.Insert(extra));
            filled=new OfflinePack("Filled",filled.Insert(extra));
        }
        Reject(()=>filled.Insert(note1));
        string dir=Path.Combine(Path.GetFullPath(".build"),Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string temp=Path.Combine(dir,"F01P09.MPK");
        string numbered=Path.Combine(dir,"F01P01.MPK");
        try
        {
            OfflinePack.Save(temp,raw);
            Reject(()=>OfflinePack.Save(temp,blank));
            Check(OfflinePack.Load(temp).SequenceEqual(raw));
            using(var window=new Desk())
            {
                Initialize(window);
                OfflinePack.Save(numbered,raw);
                window.Open(false,dir);
                Check(window.RightPane.File.Name=="F01P01" && window.RightPane.Notes.Items.Count==1);
            }
        }
        finally { File.Delete(temp); File.Delete(numbered); Directory.Delete(dir); }
        Console.WriteLine("PASS Windows offline parser, note round trip, limits, planner, exclusive output and form initialization");
    }
}
