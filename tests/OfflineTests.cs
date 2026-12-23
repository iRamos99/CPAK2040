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

    [STAThread]
    static void Main(string[] args)
    {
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
        var source=new OfflinePack("F01P01",raw);
        Check(source.Used==3 && source.Notes[0].Title=="ABC0.A");
        Check(source.Notes[0].Encode().SequenceEqual(note1.Encode()));
        var left=new Side {File=new PackFile("F01P01.MPK",raw)};
        var right=new Side {File=new PackFile("right.mpk",blank)};
        var moving=Desk.Simulate(left,right,source.Notes.ToArray(),true,n=>DialogResult.Cancel);
        Check(new OfflinePack("source",moving[left.File]).Used==0);
        Check(new OfflinePack("dest",moving[right.File]).Used==3);
        Check(left.File.Read(0).Used==3 && right.File.Read(0).Used==0);
        right.File.Current=moving[right.File];
        foreach(var result in new[]{DialogResult.No,DialogResult.Cancel})
            Check(Desk.Simulate(right,left,new[]{note1},true,n=>result).Count==0);
        Check(Desk.Simulate(right,left,new[]{note1},true,n=>DialogResult.Yes).Count==2);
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
            using(var window=new OfflineWindow())
            {
                var grids=window.Controls.OfType<ListView>().ToArray();
                var packs=grids.Single(g=>g.CheckBoxes);
                var notes=grids.Single(g=>!g.CheckBoxes);
                var buttons=window.Controls.OfType<Button>();
                var export=buttons.Single(b=>b.Text.StartsWith("Export"));
                var preview=buttons.Single(b=>b.Text.StartsWith("Preview"));
                // Force native selection events without displaying the window.
                foreach(Control control in window.Controls) GC.KeepAlive(control.Handle);
                window.Populate(new[]{temp});
                Check(notes.Items.Count==1 && !export.Enabled && !preview.Enabled);
                notes.Items[0].Selected=true;
                Check(export.Enabled);
                Check(packs.Items[0].Checked);
                packs.Items[0].Checked=false;
                Check(packs.Items[0].Checked);
                OfflinePack.Save(numbered,raw);
                window.Populate(new[]{numbered,temp});
                Check(preview.Enabled && !packs.Items[0].Checked);
                packs.Items[0].Checked=true;
                Check(!preview.Enabled);
                packs.Items[0].Checked=false;
                Check(preview.Enabled);
            }
        }
        finally { File.Delete(temp); File.Delete(numbered); Directory.Delete(dir); }
        Console.WriteLine("PASS Windows offline parser, note round trip, limits, planner, exclusive output and form initialization");
    }
}
