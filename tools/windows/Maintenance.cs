using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

// Legacy maintenance and unified USB both expose read-only snapshots.
internal sealed class CardSnapshot
{
    internal const int FlashSize=2097152, Start=0x98000;
    internal readonly byte[] Flash, Report;
    internal readonly string Board;
    internal readonly int Selected;
    internal readonly bool Unified;
    internal string Root {get; private set;}
    internal ulong Session {get {return BitConverter.ToUInt64(Report,48);}}
    static uint Word(byte[] data,int offset) { return BitConverter.ToUInt32(data,offset); }

    internal static uint Crc(byte[] data,int offset,int length)
    {
        uint crc=UInt32.MaxValue;
        for(int i=offset;i<offset+length;i++)
        {
            crc^=data[i];
            for(int bit=0;bit<8;bit++) crc=(crc>>1)^((crc&1)!=0?0xedb88320u:0u);
        }
        return ~crc;
    }
    bool Record(int offset,string magic)
    {
        return Encoding.ASCII.GetString(Flash,offset,4)==magic && Word(Flash,offset+4)==1 &&
            Flash.Skip(offset+8).Take(5).All(b=>b==255) &&
            Word(Flash,offset+252)==Crc(Flash,offset,252);
    }

    internal CardSnapshot(byte[] report,byte[] image)
    {
        Unified=report.Length==64 && Encoding.ASCII.GetString(report,0,8)=="CPAK46U1";
        PakFiles.Require(report.Length==64 && image.Length==FlashSize &&
            (Unified || Encoding.ASCII.GetString(report,0,8)=="CPAK44A1") && Word(report,60)==Crc(report,0,60) &&
            Word(report,16)==FlashSize && Word(report,20)==Start && Word(report,24)==PakFiles.Size &&
            Word(report,28)==PakFiles.Count && Word(report,32)==1 && Word(report,36)<PakFiles.Count &&
            (Unified ? Word(report,44)==7 && BitConverter.ToUInt64(report,48)!=0 && Word(report,56)==0 :
             Word(report,44)==1 && report.Skip(48).Take(12).All(b=>b==0)),"Invalid device capabilities or report checksum.");
        Board=BitConverter.ToString(report,8,8).Replace("-","");
        PakFiles.Require(Board!="0000000000000000" && Board!="FFFFFFFFFFFFFFFF","Invalid board ID.");
        Report=(byte[])report.Clone();
        Flash=(byte[])image.Clone();
        PakFiles.Require(Word(Report,40)==Crc(Flash,0,FlashSize),"Physical flash checksum mismatch.");
        PakFiles.Require(Record(0x95000,"LAY\x01") && Record(0x96000,"LAY\x01"),"Unsupported layout or damaged mirror.");
        Selected=(int)Word(Report,36);
        int stored=Record(0x97000,"SEL\x01") && Flash[0x9700d]<45 ? Flash[0x9700d] : 0;
        PakFiles.Require(Selected==stored,"Reported selection differs from flash.");
    }

    static byte[] ReadExact(string path,int length)
    {
        using(var reader=new BinaryReader(File.OpenRead(path))) {
            PakFiles.Require(reader.BaseStream.Length==length,"Unexpected length on "+path);
            byte[] data=reader.ReadBytes(length);
            PakFiles.Require(data.Length==length,"Short device read.");
            return data;
        }
    }
    static string Find()
    {
        var roots=DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Removable && d.IsReady &&
            (d.VolumeLabel=="CPAK44READ" || d.VolumeLabel==PakFiles.UnifiedLabel || d.VolumeLabel==PakFiles.Label)).ToArray();
        PakFiles.Require(roots.Length==1,"Connect exactly one Pico in unified USB or legacy maintenance mode.");
        return roots[0].Name;
    }
    internal static CardSnapshot Capture()
    {
        string root=Find();
        bool unified=PakFiles.CheckMaintenance(root);
        string device=Path.Combine(root,"DEVICE.BIN");
        var report=ReadExact(device,64);
        var card=new CardSnapshot(report,ReadExact(Path.Combine(root,"FLASH.BIN"),FlashSize));
        PakFiles.Require(card.Unified==unified,"Disk and report versions differ.");
        if(unified) card.VerifyViews(i=>ReadExact(Path.Combine(root,PakFiles.Name(i)),PakFiles.Size));
        if(unified) {
            using(var hid=new BatchHid()) card.CheckSession(hid.Read());
        }
        card.Root=root;
        PakFiles.Require(root==Find() && PakFiles.CheckMaintenance(root)==unified && report.SequenceEqual(ReadExact(device,64)),"Device changed during capture.");
        return card;
    }

    internal void CheckSession(byte[] hello)
    {
        PakFiles.Require(Unified && hello.Length==64 && Encoding.ASCII.GetString(hello,0,4)=="HID1" &&
            hello[4]==(PendingBatch?1:0) && BitConverter.ToUInt64(hello,8)==Session &&
            hello.Skip(16).Take(8).SequenceEqual(Report.Skip(8).Take(8)) &&
            Word(hello,24)==Word(Report,40) && Word(hello,60)==Crc(hello,0,60),
            "The disk and HID session disagree. Reconnect and capture again.");
    }

    internal void VerifyViews(Func<int,byte[]> read)
    {
        for(int i=0;i<PakFiles.Count;i++)
            PakFiles.Require(Pack(i).SequenceEqual(read(i)),"Flash and Explorer disagree on "+PakFiles.Name(i));
    }

    internal void CheckReconnect(CardSnapshot next,Collection45 project)
    {
        PakFiles.Require(Unified && next.Unified && Board==next.Board && Session!=next.Session &&
            !next.PendingBatch && Selected==next.Selected &&
            Flash.Take(0x8b000).SequenceEqual(next.Flash.Take(0x8b000)) &&
            Flash.Skip(0x95000).Take(Start-0x95000).SequenceEqual(next.Flash.Skip(0x95000).Take(Start-0x95000)) &&
            next.Differences(project).Length==0,"Fresh session, firmware, layout, selection or pack verification failed.");
    }

    internal byte[] Pack(int index)
    {
        PakFiles.Require(index>=0 && index<PakFiles.Count,"Invalid unit.");
        var bytes=new byte[PakFiles.Size];
        Buffer.BlockCopy(Flash,Start+index*PakFiles.Size,bytes,0,bytes.Length);
        return bytes;
    }

    internal string Save(string parent)
    {
        OfflinePack.Local(parent);
        string dir=PakFiles.Save(parent,"Capture-"+Board,0,45,Pack);
        OfflinePack.Save(Path.Combine(dir,"DEVICE.BIN"),Report);
        OfflinePack.Save(Path.Combine(dir,"FLASH.BIN"),Flash);
        OfflinePack.Save(Path.Combine(dir,"CAPTURE.txt"),Encoding.ASCII.GetBytes(
            Encoding.ASCII.GetString(Report,0,8)+"\r\nUTC="+DateTime.UtcNow.ToString("O")+"\r\nBoard="+Board+
            "\r\nSelected="+PakFiles.Name(Selected)+"\r\nFlashSHA256="+PakFiles.Hash(Flash)+"\r\n"));
        var check=new Collection45(dir);
        PakFiles.Require(check.Trusted && Differences(check).Length==0,"Saved capture differs from flash.");
        return dir;
    }

    internal bool PendingBatch {
        get { return Flash.Skip(0x93000).Take(8192).Any(x=>x!=255); }
    }

    internal enum Difference { Unknown, ProjectOnly, DeviceOnly, Conflict }
    internal Dictionary<int,Difference> Changes(Collection45 collection,Pairing pairing)
    {
        PakFiles.Require(pairing==null || pairing.Board==Board,"Wrong Pico.");
        var changed=Differences(collection);
        var changes=new Dictionary<int,Difference>();
        Collection45 baseline=null;
        if(pairing!=null && pairing.Verified!="")
            baseline=collection.Project.Read(Encoding.ASCII.GetBytes(pairing.Verified)).Snapshot;
        for(int i=0;i<45;i++) {
            var file=collection.Files[i];
            if(!changed.Contains(file.Name)) continue;
            Difference why=Difference.Unknown;
            if(baseline!=null) {
                var old=baseline.Files[i].Original;
                why=old.SequenceEqual(file.Current)?Difference.DeviceOnly:
                    old.SequenceEqual(Pack(i))?Difference.ProjectOnly:Difference.Conflict;
            }
            changes.Add(i,why);
        }
        return changes;
    }
    internal static string Reason(Difference change)
    {
        switch(change) {
            case Difference.DeviceOnly: return "Device changed";
            case Difference.ProjectOnly: return "Project changed";
            case Difference.Conflict: return "Conflict";
            default: return "Different, no common revision";
        }
    }
    internal string[] Comparison(Collection45 collection,Pairing pairing)
    {
        var changes=Changes(collection,pairing);
        var lines=new List<string> { (45-changes.Count)+" equal   /   "+changes.Count+" different" };
        foreach(var change in changes)
            lines.Add(collection.Files[change.Key].Name+"    "+Reason(change.Value));
        return lines.ToArray();
    }

    internal Dictionary<PackFile,byte[]> Pull(Collection45 project,Pairing binding,IEnumerable<int> selected)
    {
        PakFiles.Require(binding!=null,"Pair first.");
        var differences=Changes(project,binding);
        var edits=new Dictionary<PackFile,byte[]>();
        foreach(int index in selected) {
            PakFiles.Require(differences.ContainsKey(index),"Not a changed pack.");
            var file=project.Files[index];
            PakFiles.Require(!file.Locked,"Unlock "+file.Name+" first.");
            edits.Add(file,Pack(index));
        }
        return edits;
    }

    internal string[] Differences(Collection45 collection)
    {
        collection.RequireStandard();
        PakFiles.Require(collection.Trusted && !collection.Files.Any(f=>f.Changed),"Save and verify the project first.");
        return collection.Files.Where((f,i)=>!Pack(i).SequenceEqual(f.Current)).Select(f=>f.Name).ToArray();
    }
}

internal sealed class Pairing
{
    internal string Board, Alias, Verified;
    static string PathFor(Project project) { return Path.Combine(project.Folder,".cpak","device.txt"); }
    internal static Pairing Load(Project project)
    {
        string path=PathFor(project);
        if(!File.Exists(path)) return null;
        var lines=Encoding.UTF8.GetString(OfflinePack.Load(path)).Split('\n');
        PakFiles.Require(lines.Length==5 && lines[0]=="CPAKPAIR1" && lines[1]==project.Id &&
            lines[2].Length==16 && lines[2].All(Uri.IsHexDigit),"Invalid project pairing.");
        return new Pairing {Board=lines[2],Alias=lines[3],Verified=lines[4]};
    }
    static string Index(string board)
    {
        PakFiles.Require(board.Length==16 && board.All(Uri.IsHexDigit),"Invalid identity.");
        return Path.Combine(Journal.Folder,"linked-"+board+".txt");
    }
    internal static string Previous(string board,string path)
    {
        string file=Index(board);
        if(!File.Exists(file)) return "";
        var others=File.ReadAllLines(file).Where(s=>!String.Equals(s,path,StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return others.Length==0?"":"Other projects previously paired here:\r\n"+String.Join("\r\n",others)+"\r\n\r\n";
    }
    internal static bool VerifyMatch(CardSnapshot card,Collection45 saved)
    {
        saved.RequireStandard();
        var pair=Load(saved.Project);
        if(card.PendingBatch || pair==null || pair.Board!=card.Board || card.Differences(saved).Length!=0) return false;
        if(pair.Verified!=Encoding.ASCII.GetString(saved.Project.Head))
            Bind(saved.Project,card.Board,pair.Alias,true);
        return true;
    }
    internal static void Bind(Project project,string board,string alias,bool verified)
    {
        string index=Index(board);
        OfflinePack.Local(index);
        Directory.CreateDirectory(Journal.Folder);
        var old=Load(project);
        PakFiles.Require(old==null || old.Board==board,"Different Pico. Clone the project to pair another device.");
        PakFiles.Require(alias.Trim().Length>0 && alias.Length<=80 && !alias.Any(Char.IsControl),"Choose a short device alias.");
        string path=PathFor(project);
        string temp=path+"."+Guid.NewGuid().ToString("N");
        string baseline=verified ? Encoding.ASCII.GetString(project.Head) : old==null?"":old.Verified;
        OfflinePack.Save(temp,Encoding.UTF8.GetBytes(String.Join("\n",new[]{"CPAKPAIR1",project.Id,board,alias.Trim(),baseline})));
        if(old==null) File.Move(temp,path);
        else File.Replace(temp,path,null);
        if(!File.Exists(index) || !File.ReadAllLines(index).Contains(project.Folder,StringComparer.OrdinalIgnoreCase))
            File.AppendAllText(index,project.Folder+Environment.NewLine);
    }
}
