using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;

internal sealed class PackFile
{
    internal string PathName, Problem;
    internal byte[] Original, Current;
    internal bool Locked { get; set; }
    internal bool Changed { get { return Current!=null && (Original==null || !Original.SequenceEqual(Current)); } }
    internal string Name { get { return Path.GetFileNameWithoutExtension(PathName).ToUpperInvariant(); } }
    internal int Count { get { return 1; } }

    internal PackFile(string path)
    {
        PathName=Path.GetFullPath(path);
        try { Current=Original=OfflinePack.Load(PathName); }
        catch(Exception ex) { Problem=ex.Message; }
    }
    internal byte[] Slice(int index)
    {
        PakFiles.Require(index>=0 && index<Count && Current!=null,Problem ?? "Unavailable image.");
        return Current.Skip(index*PakFiles.Size).Take(PakFiles.Size).ToArray();
    }
    internal OfflinePack Read(int index) { return new OfflinePack(Name,Slice(index)); }
    internal string Describe(int index,out OfflinePack pack)
    {
        pack=null;
        if (Problem!=null) return Problem;
        try {
            pack=Read(index);
            return pack.Notes.Count==0 ? "Empty" : "Valid";
        } catch(InvalidDataException e) { return "Invalid - "+e.Message; }
    }
}

internal sealed class Collection45
{
    internal readonly string Folder;
    internal readonly List<PackFile> Files=new List<PackFile>();
    internal string Error;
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
