using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// A proposal owns immutable images. No project state changes until Stage.
internal sealed class OfflineLayout
{
    readonly PackFile[] folder;
    readonly byte[][] original;
    readonly List<byte[]> packs;
    internal int Count { get { return packs.Count; } }
    internal int Width(int i) { return packs[i].Length/PakFiles.Size; }
    internal int Start(int i) { return packs.Take(i).Sum(p=>p.Length/PakFiles.Size); }
    internal bool Changed { get { return Edits().Count!=0; } }

    internal OfflineLayout(PackFile[] files)
    {
        PakFiles.Require(files.Length==9 && files.All(f=>f.Current!=null),"Choose a complete folder.");
        folder=files;
        original=files.Select(f=>f.Current).ToArray();
        packs=original.Take(8).Where(b=>b.Length>0).ToList();
        PakFiles.Require(packs.Sum(b=>b.Length)==8*PakFiles.Size && original[8].Length==PakFiles.Size,
            "Invalid folder or P09.");
    }
    static IEnumerable<PakNote> Notes(byte[] data)
    {
        if(data.All(b=>b==255)) return new PakNote[0];
        return new OfflinePack("Layout",data).Notes;
    }
    static byte[] Build(int width,IEnumerable<PakNote> notes)
    {
        byte[] bytes=PackFile.Format(width);
        foreach(var note in notes) bytes=new OfflinePack("Layout",bytes).Insert(note);
        return bytes;
    }
    internal string Describe(int index)
    {
        try {
            var notes=Notes(packs[index]).ToList();
            return notes.Sum(n=>n.Pages)+"/"+(125*Width(index)-2)+" pages    /    "+notes.Count+"/16 notes";
        } catch(InvalidDataException error) { return "Check · "+error.Message; }
    }
    void CheckTail(int index)
    {
        PakFiles.Require(index>=0 && index<Count,"Choose a configurable pack.");
        foreach(var f in folder.Skip(index).Take(8-index))
            PakFiles.Require(!f.Locked && f.Problem==null,"Cannot resize or renumber "+f.Name+". Check its lock and image.");
    }
    internal string MergeStatus(int index)
    {
        try {
            CheckTail(index);
            PakFiles.Require(index+1<Count,"P09 cannot be merged.");
            int width=Width(index)+Width(index+1);
            PakFiles.Require(width<=4,"The maximum preview is four units.");
            var notes=Notes(packs[index]).Concat(Notes(packs[index+1])).ToList();
            PakFiles.Require(notes.Count<=16,"Combined directory exceeds 16 notes.");
            PakFiles.Require(notes.Select(n=>n.Key).Distinct().Count()==notes.Count,"Duplicate note identities.");
            if(width==4) return "128 KiB preview only · "+notes.Sum(n=>n.Pages)+"/498 pages · "+notes.Count+"/16 notes.";
            return "";
        } catch(InvalidDataException error) { return error.Message; }
    }
    internal void Merge(int index)
    {
        string reason=MergeStatus(index);
        PakFiles.Require(reason=="",reason);
        var combined=Build(Width(index)+Width(index+1),Notes(packs[index]).Concat(Notes(packs[index+1])));
        packs[index]=combined;
        packs.RemoveAt(index+1);
    }
    internal void Split(int index)
    {
        CheckTail(index);
        int width=Width(index);
        PakFiles.Require(width>=2,"Choose an expanded pack.");
        var notes=Notes(packs[index]).ToArray();
        int excess=notes.Sum(n=>n.Pages)-(125*(width-1)-2);
        // At most 16 notes. Find the smallest whole-note subset that frees enough pages.
        // Prefer later entries on ties and never truncate a note.
        int best=-1, moved=124;
        for(int mask=(1<<notes.Length)-1;mask>=0;mask--) {
            int pages=0;
            for(int i=0;i<notes.Length;i++) if((mask&(1<<i))!=0) pages+=notes[i].Pages;
            if(pages>=excess && pages<moved) { best=mask; moved=pages; }
        }
        PakFiles.Require(best>=0,"Whole notes do not fit after splitting. Move notes elsewhere first.");
        var left=Build(width-1,notes.Where((n,i)=>(best&(1<<i))==0));
        var right=Build(1,notes.Where((n,i)=>(best&(1<<i))!=0));
        packs[index]=left;
        packs.Insert(index+1,right);
    }
    internal Dictionary<PackFile,byte[]> Edits()
    {
        var changes=new Dictionary<PackFile,byte[]>();
        for(int i=0;i<8;i++) {
            var next=i<Count?packs[i]:new byte[0];
            PakFiles.Require(ReferenceEquals(folder[i].Current,original[i]),"Layout changed. Reopen the editor.");
            if(next.SequenceEqual(original[i])) continue;
            PakFiles.Require(!folder[i].Locked,"Unlock "+folder[i].Name+" before changing layout.");
            changes.Add(folder[i],next);
        }
        return changes;
    }
}

internal sealed partial class Desk
{
    internal void StageLayout(OfflineLayout layout)
    {
        PakFiles.Require(Backup!=null && Backup.Trusted && Backup.Project!=null && !Project.InHistory(Backup.Folder),
            "Open a working project to stage layout changes.");
        var edits=layout.Edits();
        PakFiles.Require(edits.Keys.All(f=>Backup.Files.Contains(f) && !f.Name.EndsWith("P09")),"Wrong project or reserved pack.");
        foreach(var pair in edits) pair.Key.VerifiedRestore=pair.Value;
        Apply(edits);
    }

    internal void StageMoves(PackFile source,int pages,int slots,string rules,string reviewed)
    {
        PakFiles.Require(Backup!=null && Backup.Project!=null && Backup.Trusted && !Project.InHistory(Backup.Folder),
            "Open a working project to move notes.");
        var edits=new Dictionary<PackFile,byte[]>();
        PakFiles.Require(source!=null && Backup.Files.Contains(source) && !source.Inactive,"Select a project pack.");
        var remaining=source.Current;
        var result=Consolidate(Backup,source,pages,slots,rules,(note,id,reason)=>{
            if(id==null) return;
            var target=Backup.Files.Single(f=>f.Name==id);
            byte[] bytes;
            if(!edits.TryGetValue(target,out bytes)) bytes=target.Current;
            edits[target]=new OfflinePack(id,bytes).Insert(note);
            remaining=new OfflinePack(source.Name,remaining).Remove(note);
        });
        PakFiles.Require(result==reviewed && edits.Count!=0,"Preview the current moves first.");
        edits.Add(source,remaining);
        Apply(edits);
    }
}
