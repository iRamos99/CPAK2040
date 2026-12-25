using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;

// Revision directories contain normal 45-pack snapshots. Only HEAD publishes
// a new revision. Follow verified parent pointers, never enumerate staging files.
internal sealed class Project
{
    internal readonly string Folder, Id, Name;
    internal byte[] Head;
    internal string HeadPath { get { return Path.Combine(Folder,".cpak","HEAD"); } }
    internal string History { get { return Path.Combine(Folder,".cpak","revisions"); } }
    static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);

    internal static bool InHistory(string path)
    {
        return Path.GetFullPath(path).Split('\\').Any(s=>
            s.Equals(".cpak",StringComparison.OrdinalIgnoreCase) ||
            s.Equals(".cpak-history",StringComparison.OrdinalIgnoreCase));
    }
    static string Key()
    {
        return Guid.NewGuid().ToString("N");
    }
    static string Token(string id)
    {
        Guid guid;
        PakFiles.Require(Guid.TryParseExact(id,"N",out guid),"Invalid project or revision ID.");
        return guid.ToString("N");
    }
    static string Clean(string s)
    {
        return s.Replace("\n"," ").Replace("\r"," ").Replace("\t"," ").Trim();
    }
    Project(string folder,string id,string name)
    {
        Folder=folder; Id=Token(id); Name=Clean(name);
        PakFiles.Require(Name.Length>0 && Name.Length<=120,"Project name must be 1 to 120 characters.");
    }

    internal static Project Open(Collection45 backup)
    {
        string path=Path.Combine(backup.Folder,"PROJECT.txt");
        if(!File.Exists(path)) {
            PakFiles.Require(!Directory.Exists(Path.Combine(backup.Folder,".cpak")),"Missing project metadata.");
            return null;
        }
        var lines=Utf8.GetString(OfflinePack.Load(path)).Split('\n');
        PakFiles.Require(lines.Length==3 && lines[0]=="CPAKPROJECT 1","Unsupported project.");
        var project=new Project(backup.Folder,lines[1],lines[2]);
        project.Head=OfflinePack.Load(project.HeadPath);
        var revision=project.Read(project.Head);
        PakFiles.Require(backup.Layout.SequenceEqual(revision.Snapshot.Layout) &&
            backup.Manifest.SequenceEqual(revision.Snapshot.Manifest),"Working files differ from saved revision.");
        for(int i=0;i<45;i++)
        {
            var f=backup.Files[i];
            f.ProjectMember=true;
            f.SavedLock=f.Locked=revision.Snapshot.Files[i].Locked;
        }
        return project;
    }

    internal static Collection45 Create(string folder,string name,Collection45 source)
    {
        folder=Path.GetFullPath(folder);
        OfflinePack.Local(folder);
        PakFiles.Require(!InHistory(folder) && !Directory.Exists(folder) && !File.Exists(folder),
                         "Choose a new project directory outside history.");
        PakFiles.Require(source==null || (source.Trusted && !source.Files.Any(f=>f.Changed)),
                         "A verified, saved collection is required.");
        var parent=Path.GetDirectoryName(folder);
        PakFiles.Require(Directory.Exists(parent),"Select an existing parent directory.");
        string staging=Path.Combine(parent,".cpak-new-"+Key());
        var project=new Project(staging,Key(),name);
        // Save the work tree and the initial snapshot independently.
        Collection45 backup=source;
        if(source!=null && source.Expanded) {
            Directory.CreateDirectory(staging);
            foreach(var file in source.Files) OfflinePack.Save(Path.Combine(staging,Path.GetFileName(file.PathName)),file.Original);
            OfflinePack.Save(Path.Combine(staging,"LAYOUT.txt"),source.LayoutBytes());
            OfflinePack.Save(Path.Combine(staging,"SHA256SUMS.txt"),source.HashList());
        } else {
            string working=PakFiles.Save(parent,".cpak-initial",0,45,
                i=>source==null ? PackFile.Format() : source.Files[i].Original);
            Directory.Move(working,staging);
            backup=new Collection45(staging);
            PakFiles.Require(backup.Trusted,"Initial project verification failed.");
            if(source!=null)
                for(int i=0;i<45;i++) backup.Files[i].Locked=source.Files[i].Locked;
        }
        Directory.CreateDirectory(project.History);
        OfflinePack.Save(Path.Combine(staging,"PROJECT.txt"),Utf8.GetBytes("CPAKPROJECT 1\n"+project.Id+"\n"+project.Name));
        OfflinePack.Save(project.HeadPath,project.Prepare(backup,source==null?"New project":"Copied collection"));
        var verified=new Collection45(staging);
        PakFiles.Require(verified.Trusted && verified.Project!=null,"Could not verify new project.");
        Directory.Move(staging,folder);
        return new Collection45(folder);
    }

    internal byte[] Prepare(Collection45 backup,string message)
    {
        string id=Key();
        string dir=Path.Combine(History,id);
        OfflinePack.Local(dir);
        Directory.CreateDirectory(dir);
        foreach(var file in backup.Files)
            OfflinePack.Save(Path.Combine(dir,Path.GetFileName(file.PathName)),file.Current);
        var manifest=backup.HashList();
        var layout=backup.LayoutBytes();
        OfflinePack.Save(Path.Combine(dir,"LAYOUT.txt"),layout);
        OfflinePack.Save(Path.Combine(dir,"SHA256SUMS.txt"),manifest);
        string parent=Head==null?"":Utf8.GetString(Head);
        string text=String.Join("\n",new[]{"CPAKREV 1",Id,id,parent,DateTime.UtcNow.ToString("O"),
            Clean(message),PakFiles.Hash(layout),PakFiles.Hash(manifest),
            String.Concat(backup.Files.Select(f=>f.Locked?"1":"0"))});
        byte[] record=Utf8.GetBytes(text);
        OfflinePack.Save(Path.Combine(dir,"revision.txt"),record);
        byte[] pointer=Utf8.GetBytes(id+" "+PakFiles.Hash(record));
        Read(pointer);
        return pointer;
    }

    internal sealed class Revision
    {
        internal string Id, Message;
        internal DateTime When;
        internal byte[] Parent;
        internal Collection45 Snapshot;
    }
    internal Revision Read(byte[] pointer,bool verify=true)
    {
        string[] parts=Utf8.GetString(pointer).Split(' ');
        PakFiles.Require(parts.Length==2,"Invalid history pointer.");
        string key=Token(parts[0]), dir=Path.Combine(History,key);
        var record=OfflinePack.Load(Path.Combine(dir,"revision.txt"));
        PakFiles.Require(PakFiles.Hash(record)==parts[1],"Damaged revision record.");
        string[] lines=Utf8.GetString(record).Split('\n');
        PakFiles.Require((lines.Length==8 || lines.Length==9) && lines[0]=="CPAKREV 1" && lines[1]==Id && lines[2]==key,
                         "Revision belongs to a different project.");
        var snapshot=verify?new Collection45(dir):null;
        if(verify) PakFiles.Require(snapshot.Trusted && PakFiles.Hash(snapshot.Layout)==lines[6] &&
            PakFiles.Hash(snapshot.Manifest)==lines[7],"Damaged snapshot "+key);
        if(verify && lines.Length==9)
        {
            PakFiles.Require(lines[8].Length==45 && lines[8].All(c=>c=='0'||c=='1'),"Invalid revision locks.");
            for(int i=0;i<45;i++) snapshot.Files[i].Locked=lines[8][i]=='1';
        }
        return new Revision { Id=key, Message=lines[5], Snapshot=snapshot,
            When=DateTime.Parse(lines[4],null,System.Globalization.DateTimeStyles.RoundtripKind).ToLocalTime(),
            Parent=lines[3]==""?null:Utf8.GetBytes(lines[3]) };
    }

    internal static string Diff(byte[] before,byte[] after)
    {
        if(before.Length!=after.Length)
            return (before.Length/1024)+" KiB -> "+(after.Length/1024)+" KiB    "+PackSummary(after);
        var previous=Readable(before);
        var next=Readable(after);
        if(previous==null || next==null)
            return Describe(previous,before)+" -> "+Describe(next,after);
        var a=previous.Notes.ToDictionary(n=>n.Key);
        var b=next.Notes.ToDictionary(n=>n.Key);
        var summary=new List<string>();
        foreach(var key in a.Keys.Union(b.Keys))
        {
            if(!a.ContainsKey(key)) summary.Add("+ "+b[key].Title);
            else if(!b.ContainsKey(key)) summary.Add("- "+a[key].Title);
            else if(!a[key].Data.SequenceEqual(b[key].Data)) summary.Add("Changed "+a[key].Title);
        }
        return summary.Count>0 ? String.Join(", ",summary) : "Pack image changed (same note titles and data)";
    }

    internal static string PackSummary(byte[] image) { return Describe(Readable(image),image); }

    static OfflinePack Readable(byte[] image)
    {
        try { return new OfflinePack("Pack",image); }
        catch(InvalidDataException) { return null; }
    }

    static string Describe(OfflinePack pack,byte[] image)
    {
        if(image.Length==0) return "Unused slot";
        if(pack==null) return image.All(b=>b==255)?"Blank":"Check (unreadable pack)";
        int count=pack.Notes.Count;
        return count==0 ? "Formatted, empty" : "Formatted, "+count+(count==1?" note (":" notes (")+
            String.Join(", ",pack.Notes.Select(n=>n.Title))+")";
    }
}
