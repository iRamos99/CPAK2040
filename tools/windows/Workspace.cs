using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;

internal sealed class PackFile
{
    internal string PathName, Problem;
    internal byte[] Original, Current, VerifiedRestore;
    internal bool Locked { get; set; }
    internal bool ProjectMember, SavedLock;
    internal bool LockChanged { get { return ProjectMember && SavedLock!=Locked; } }
    internal bool Changed { get { return ContentChanged || LockChanged; } }
    internal bool ContentChanged { get { return Current!=null && !ReferenceEquals(Original,Current) && (Original==null || !Original.SequenceEqual(Current)); } }
    internal string Name { get { return Path.GetFileNameWithoutExtension(PathName).ToUpperInvariant(); } }
    internal int Count { get; private set; }
    internal PackFile(string path,byte[] fresh)
    {
        PathName=Path.GetFullPath(path);
        Current=fresh;
        Count=1;
    }
    internal byte[] Replace(int index,byte[] raw,byte[] basis)
    {
        PakFiles.Require(Problem==null && index>=0 && index<Count && raw.Length==PakFiles.Size,"Invalid member.");
        new OfflinePack(Name,raw);
        byte[] result=(byte[])basis.Clone();
        Buffer.BlockCopy(raw,0,result,index*PakFiles.Size,PakFiles.Size);
        return result;
    }
    internal static byte[] Format()
    {
        var b=new byte[PakFiles.Size];
        byte[] serial=new byte[24];
        using(var rng=System.Security.Cryptography.RandomNumberGenerator.Create()) rng.GetBytes(serial);
        serial.CopyTo(b,32);
        b[57]=1; b[58]=1;
        int sum=Enumerable.Range(0,14).Sum(i=>256*b[32+2*i]+b[33+2*i])&65535;
        int inverse=(0xfff2-sum)&65535;
        b[60]=(byte)(sum>>8); b[61]=(byte)sum;
        b[62]=(byte)(inverse>>8); b[63]=(byte)inverse;
        foreach(int pos in new[]{96,128,192}) Buffer.BlockCopy(b,32,b,pos,32);
        for(int page=5;page<128;page++) b[257+page*2]=3;
        b[257]=(byte)((123*3)%256);
        Buffer.BlockCopy(b,256,b,512,256);
        new OfflinePack("Empty",b);
        return b;
    }

    internal PackFile(string path)
    {
        PathName=Path.GetFullPath(path);
        try {
            Current=Original=OfflinePack.Load(PathName,4*PakFiles.Size);
            if(Current.Length==PakFiles.Size) {
                Count=1;
                if(Current[58]>1 && Current[58]<=8 && Current[58]==Current[122] &&
                   Current[58]==Current[154] && Current[58]==Current[218])
                    Problem="Unsupported multi-bank ID";
            } else if(Current.Length==4*PakFiles.Size) {
                Count=4;
                for(int i=0;i<4;i++) Read(i);
            } else Problem="Unsupported size";
        }
        catch(Exception ex) { Problem=Count==4 ? "Unsupported bundle - "+ex.Message : ex.Message; Count=0; }
    }
    internal byte[] Slice(int index)
    {
        PakFiles.Require(index>=0 && index<Count && Current!=null,Problem ?? "Unavailable image.");
        byte[] data=new byte[PakFiles.Size];
        Buffer.BlockCopy(Current,index*PakFiles.Size,data,0,data.Length);
        return data;
    }
    internal OfflinePack Read(int index) { return new OfflinePack(Name,Slice(index)); }
    // Stage and undo swap immutable snapshots. Avoid walking every chain
    // during every paint or local file selection.
    byte[] cached;
    int member;
    OfflinePack parsed;
    string description;
    internal string Describe(int index,out OfflinePack pack)
    {
        if(description==null || member!=index || cached!=Current)
        {
            description=Classify(index,out parsed);
            cached=Current;
            member=index;
        }
        pack=parsed;
        return description;
    }
    string Classify(int index,out OfflinePack pack)
    {
        pack=null;
        if (Problem!=null) return Problem;
        try {
            if(Slice(index).All(b=>b==255)) return "Erased";
            pack=Read(index);
            return pack.Notes.Count==0 ? "Empty" : "Valid";
        } catch(InvalidDataException e) { return "Damaged - "+e.Message; }
    }
}

internal sealed class Collection45
{
    internal readonly string Folder;
    internal readonly List<PackFile> Files=new List<PackFile>();
    internal string Error;
    internal readonly Project Project;
    internal byte[] Layout, Manifest;
    internal bool Trusted { get { return Error==null; } }
    internal string LayoutPath { get { return Path.Combine(Folder,"LAYOUT.txt"); } }
    internal string ManifestPath { get { return Path.Combine(Folder,"SHA256SUMS.txt"); } }
    internal Collection45(string folder)
    {
        Folder=Path.GetFullPath(folder);
        OfflinePack.Local(Folder);
        for(int i=0;i<45;i++) Files.Add(new PackFile(Path.Combine(Folder,PakFiles.Name(i))));
        try {
            Layout=OfflinePack.Load(LayoutPath);
            Manifest=OfflinePack.Load(ManifestPath);
            string expected="CPAK2040 v0.2\nGeneration=1\nMasks=FF,FF,FF,FF,FF\nUnitBytes=32768\nCompatibility=P09\nFirst=F01P01.MPK\nFiles=45";
            PakFiles.Require(Text(Layout)==expected,"Unsupported or incomplete LAYOUT.txt.");
            PakFiles.Require(Directory.GetFiles(Folder,"*.mpk").Length==45,"Expected exactly 45 MPKs.");
            foreach(var file in Files)
                PakFiles.Require(file.Current!=null && file.Current.Length==32768,file.Name+" missing or wrong length.");
            PakFiles.Require(Text(Manifest).Split('\n').OrderBy(s=>s).SequenceEqual(
                Text(HashList()).Split('\n').OrderBy(s=>s),StringComparer.OrdinalIgnoreCase),
                "SHA256SUMS.txt differs from the files.");
            if(!Project.InHistory(Folder)) Project=Project.Open(this);
        } catch(Exception ex) { Error=ex.Message; }
    }
    static string Text(byte[] bytes)
    {
        return new UTF8Encoding(false,true).GetString(bytes).TrimStart('\ufeff').Replace("\r\n","\n").TrimEnd('\n');
    }
    internal byte[] HashList()
    {
        return Encoding.ASCII.GetBytes(String.Concat(Files.Select(f=>PakFiles.Hash(f.Current)+"  "+Path.GetFileName(f.PathName)+"\r\n")));
    }
}
