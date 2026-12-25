using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

// Windows counterpart of tools/mpk.py. Only standard, single-bank images.
internal sealed class PakNote
{
    static readonly byte[] Magic = Encoding.ASCII.GetBytes("CPAKNOTE\x01");
    internal readonly byte[] Entry, Data;
    internal readonly int Slot;
    internal int Pages { get { return Data.Length / 256; } }
    internal string Game { get { return BitConverter.ToString(Entry,0,6).Replace("-",""); } }
    internal string Key { get { return Game + BitConverter.ToString(Entry,12,20); } }

    internal static void Validate(byte[] entry)
    {
        PakFiles.Require(entry.Length == 32 && entry.Take(4).Any(x=>x!=0) &&
            (entry[4] | entry[5]) != 0 && entry[6]==0 && entry[7]>=5 &&
            entry[7]<128 && (entry[8]&2)!=0, "Invalid or incomplete note entry.");
    }

    internal PakNote(int slot, byte[] entry, byte[] data)
    {
        Validate(entry);
        PakFiles.Require(data.Length>0 && data.Length<=123*256 && data.Length%256==0,
                         "Invalid note length.");
        Slot=slot; Entry=entry; Data=data;
    }

    string Decode(int start, int length)
    {
        const string chars = " 0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ!\"#`*+,-./:=?@";
        return String.Concat(Entry.Skip(start).Take(length).TakeWhile(x=>x!=0)
            .Select(x=>x>=15 && x<=65 ? chars[x-15].ToString() : "["+x.ToString("X2")+"]"));
    }

    internal string Title
    {
        get {
            string name=Decode(16,16), ext=Decode(12,4);
            return (name=="" ? "(unnamed)" : name) + (ext=="" ? "" : "."+ext);
        }
    }

    internal byte[] Encode()
    {
        byte[] body=Magic.Concat(Entry).Concat(Data).ToArray();
        using (var sha=SHA256.Create()) return body.Concat(sha.ComputeHash(body)).ToArray();
    }

    internal static PakNote DecodeFile(byte[] bytes)
    {
        byte[] body=bytes.Take(bytes.Length-32).ToArray();
        using (var sha=SHA256.Create())
            PakFiles.Require(body.Take(Magic.Length).SequenceEqual(Magic) &&
                sha.ComputeHash(body).SequenceEqual(bytes.Skip(body.Length)), "Invalid CPNOTE or checksum.");
        return new PakNote(0,body.Skip(Magic.Length).Take(32).ToArray(),body.Skip(Magic.Length+32).ToArray());
    }
}

internal sealed class OfflinePack
{
    readonly byte[] image;
    internal readonly List<PakNote> Notes = new List<PakNote>();
    internal readonly string Name;
    internal int Used { get { return Notes.Sum(n=>n.Pages); } }
    internal bool StandardName { get { return Regex.IsMatch(Name,@"^F0[1-5]P0[1-9]\z"); } }
    internal bool Protected { get { return !StandardName || Name.EndsWith("P09"); } }

    int Word(int pos) { return image[pos]*256+image[pos+1]; }
    static byte Sum(byte[] data) { return (byte)data.Skip(266).Take(246).Sum(x=>(int)x); }

    internal OfflinePack(string name, byte[] bytes)
    {
        Name=name;
        PakFiles.Require(bytes.Length==32768,"Expected a 32 KiB MPK.");
        image=(byte[])bytes.Clone();
        foreach (int pos in new[]{96,128,192})
            PakFiles.Require(image.Skip(32).Take(32).SequenceEqual(image.Skip(pos).Take(32)),
                             "Pack ID copies disagree.");
        int sum=Enumerable.Range(0,14).Sum(i=>Word(32+i*2)) & 65535;
        PakFiles.Require(Word(60)==sum && Word(62)==((0xfff2-sum)&65535) &&
            (image[57]&1)!=0 && image[58]==1, "Invalid ID or unsupported pack size.");
        PakFiles.Require(image.Skip(256).Take(256).SequenceEqual(image.Skip(512).Take(256)) &&
            image[257]==Sum(image), "Allocation copies or checksum invalid.");
        var used=new HashSet<int>();
        for (int slot=1;slot<=16;slot++)
        {
            byte[] entry=image.Skip(768+(slot-1)*32).Take(32).ToArray();
            if (entry.All(x=>x==0)) continue;
            PakNote.Validate(entry);
            var data=new List<byte>();
            for (int page=entry[7];page!=1;page=Word(256+2*page))
            {
                PakFiles.Require(page>=5 && page<128 && used.Add(page),
                                 "Invalid link, loop or shared page in slot "+slot+".");
                data.AddRange(image.Skip(page*256).Take(256));
            }
            var note=new PakNote(slot,entry,data.ToArray());
            PakFiles.Require(!Notes.Any(n=>n.Key==note.Key),"Duplicate note identity.");
            Notes.Add(note);
        }
        for (int p=5;p<128;p++)
            PakFiles.Require(used.Contains(p) || Word(256+2*p)==3,"Orphan or invalid page "+p+".");
    }

    internal byte[] Remove(PakNote note)
    {
        var old=Notes.Single(n=>n.Key==note.Key);
        byte[] result=(byte[])image.Clone();
        Array.Clear(result,768+(old.Slot-1)*32,32);
        for(int page=old.Entry[7];page!=1;page=Word(256+page*2))
        {
            result[257+page*2]=3;
            Array.Clear(result,page*256,256);
        }
        result[257]=Sum(result);
        Buffer.BlockCopy(result,256,result,512,256);
        new OfflinePack(Name,result);
        return result;
    }

    internal byte[] Insert(PakNote note)
    {
        PakFiles.Require(!Notes.Any(n=>n.Key==note.Key),"Duplicate note identity.");
        PakFiles.Require(Notes.Count<16,"Directory full.");
        var pages=Enumerable.Range(5,123).Where(p=>Word(256+2*p)==3)
            .OrderByDescending(p=>p==note.Entry[7]).Take(note.Pages).ToList();
        PakFiles.Require(pages.Count==note.Pages,"Insufficient free pages.");
        int slot=Enumerable.Range(1,16).First(i=>!Notes.Any(n=>n.Slot==i));
        byte[] result=(byte[])image.Clone();
        int pos=768+(slot-1)*32;
        note.Entry.CopyTo(result,pos);
        result[pos+7]=(byte)pages[0];
        for (int i=0;i<pages.Count;i++)
        {
            result[257+2*pages[i]]=(byte)(i+1==pages.Count ? 1 : pages[i+1]);
            Buffer.BlockCopy(note.Data,i*256,result,pages[i]*256,256);
        }
        result[257]=Sum(result);
        Buffer.BlockCopy(result,256,result,512,256);
        var rebuilt=new OfflinePack(Name,result);
        var added=rebuilt.Notes.Single(n=>n.Slot==slot);
        PakFiles.Require(added.Key==note.Key && added.Data.SequenceEqual(note.Data) &&
            Notes.All(old=>rebuilt.Notes.Any(n=>n.Slot==old.Slot && n.Entry.SequenceEqual(old.Entry) &&
            n.Data.SequenceEqual(old.Data))),"Rebuilt image failed verification.");
        return result;
    }

    internal static void Local(string path)
    {
        string full=Path.GetFullPath(path);
        PakFiles.Require(new DriveInfo(Path.GetPathRoot(full)).DriveType==DriveType.Fixed &&
            full.IndexOf(':',2)<0,"Use a local fixed disk for offline files.");
        for (string p=full;p!=null;p=Path.GetDirectoryName(p))
            if (File.Exists(p) || Directory.Exists(p))
                PakFiles.Require((File.GetAttributes(p)&FileAttributes.ReparsePoint)==0,
                                 "Choose a local path without links.");
    }

    internal static byte[] Load(string path,int limit=32768)
    {
        Local(path);
        using (var file=File.OpenRead(path))
        using (var reader=new BinaryReader(file))
        {
            PakFiles.Require(file.Length<=limit,"Unsupported size.");
            return reader.ReadBytes((int)file.Length);
        }
    }

    internal static void Save(string path, byte[] bytes)
    {
        Local(path);
        using (var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        {
            f.Write(bytes,0,bytes.Length);
            f.Flush(true);
        }
        PakFiles.Require(Load(path,bytes.Length).SequenceEqual(bytes),"Output verification failed.");
    }

    internal string Preview(IEnumerable<OfflinePack> available, int pages, int slots, string rules,
        Action<PakNote,string,string> placement=null)
    {
        PakFiles.Require(!Protected,"Select a numbered source other than P09.");
        PakFiles.Require(pages>=0 && pages<=123 && slots>=0 && slots<=16,"Invalid reserve.");
        var allowed=new Dictionary<string,string[]>();
        foreach (string rule in rules.ToUpperInvariant().Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts=rule.Trim().Split('=');
            PakFiles.Require(parts.Length==2 && Notes.Any(n=>n.Game==parts[0]) &&
                !allowed.ContainsKey(parts[0]) && Regex.IsMatch(parts[1],@"^F0[1-5]P0[1-8](,F0[1-5]P0[1-8])*\z"),
                "Use one GAMEHEX=F01P02,F01P03 rule per source game. Separate rules with semicolons.");
            allowed.Add(parts[0],parts[1].Split(','));
        }
        var targets=available.Where(p=>!p.Protected && p.Name!=Name && p.Name.Substring(0,3)==Name.Substring(0,3))
            .ToDictionary(p=>p.Name,p=>p.Notes.ToList());
        var report=new StringBuilder();
        foreach (var note in Notes.OrderByDescending(n=>n.Pages))
        {
            var rejected=new List<string>();
            string best=null;
            int space=124;
            foreach (string id in targets.Keys.OrderBy(x=>x))
            {
                var dest=targets[id];
                int remaining=123-dest.Sum(n=>n.Pages)-note.Pages;
                if (allowed.ContainsKey(note.Game) && !allowed[note.Game].Contains(id)) rejected.Add(id+" compatibility");
                else if (dest.Any(n=>n.Key==note.Key)) rejected.Add(id+" duplicate");
                else if (dest.Count+slots>=16) rejected.Add(id+" note limit or reserve");
                else if (remaining<pages) rejected.Add(id+" page limit or reserve");
                else if (remaining<space) { best=id; space=remaining; }
            }
            if (best!=null) targets[best].Add(note);
            string reason=best!=null ? "" : rejected.Count==0 ? "No eligible packs" : String.Join(", ",rejected);
            if(placement!=null) placement(note,best,reason);
            report.AppendLine("Slot "+note.Slot+"  "+note.Title+"  ("+note.Pages+" pages) -> "+
                (best ?? "UNPLACED  "+reason));
        }
        return report.Length==0 ? "This pack is empty." : report.ToString();
    }
}
