using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;

// A rehearsal owns a private flash copy. It cannot issue device commands.
internal sealed class PushPreview
{
    readonly List<int> targets=new List<int>();
    readonly byte[] original, report;
    readonly string[] expected;
    readonly string revision, projectId, baseline;
    readonly StringBuilder details=new StringBuilder();
    internal readonly bool Blocked;
    internal int Count { get { return targets.Count; } }

    internal PushPreview(CardSnapshot card,Collection45 project,string folder)
    {
        PakFiles.Require(project.Trusted && project.Project!=null,"Open a verified project first.");
        project.RequireStandard();
        var pairing=Pairing.Load(project.Project);
        PakFiles.Require(pairing!=null && pairing.Board==card.Board,"Pair this project with the connected Pico first.");
        var changes=card.Changes(project,pairing);
        original=OfflinePack.Load(Path.Combine(folder,"FLASH.BIN"),CardSnapshot.FlashSize);
        report=OfflinePack.Load(Path.Combine(folder,"DEVICE.BIN"));
        CheckCard(card);
        PakFiles.Require(card.Differences(new Collection45(folder)).Length==0,"Recovery packs changed.");
        baseline=pairing.Verified;
        projectId=project.Project.Id;
        revision=Encoding.ASCII.GetString(project.Project.Head);
        expected=project.Files.Select(f=>PakFiles.Hash(f.Current)).ToArray();
        details.AppendLine(project.Project.Name+"    /    Revision "+revision.Substring(0,8));
        details.AppendLine("Device    "+pairing.Alias+" ("+card.Board+")    /    Keep "+PakFiles.Name(card.Selected));
        details.AppendLine("Recovery copy    "+folder);
        details.AppendLine((45-changes.Count)+" unchanged    /    "+changes.Count+" different");
        foreach(var c in changes.OrderBy(x=>x.Key)) {
            int i=c.Key;
            var file=project.Files[i];
            bool eligible=c.Value==CardSnapshot.Difference.ProjectOnly && !file.Locked;
            if(eligible) targets.Add(i);
            else Blocked=true;
            details.AppendLine();
            details.AppendLine(file.Name+"    "+(eligible?"Would replace":"Blocked")+"    "+
                CardSnapshot.Reason(c.Value)+(file.Locked?"    Locked":""));
            details.AppendLine(Project.Diff(card.Pack(i),file.Current));
        }
    }

    void CheckCard(CardSnapshot live)
    {
        PakFiles.Require(report.SequenceEqual(live.Report) && original.SequenceEqual(live.Flash),
            "Recovery copy or Pico changed. Capture again.");
    }

    internal string Run(CardSnapshot live,Collection45 saved)
    {
        CheckCard(live);
        PakFiles.Require(saved.Trusted && saved.Project!=null && saved.Project.Id==projectId &&
            revision==Encoding.ASCII.GetString(saved.Project.Head) && !saved.Files.Any(f=>f.Changed) &&
            expected.SequenceEqual(saved.Files.Select(f=>PakFiles.Hash(f.Current))),"Project changed. Preview again.");
        var link=Pairing.Load(saved.Project);
        PakFiles.Require(link!=null && link.Board==live.Board && link.Verified==baseline,"Pairing changed. Preview again.");
        if(Blocked) return "Entire batch blocked. Review locks, device changes or conflicts. Pull and save any device changes first.\r\n"+details;
        if(Count==0) return "Already identical. No writes needed.\r\n"+details;
        var batch=Begin();
        foreach(int i in targets) batch.Stage(i,saved.Files[i].Current);
        batch.Verify();
        return "Simulation passed. "+Count+(Count==1?" pack, ":" packs, ")+(Count*32)+" KiB. All 45 simulated packs verified.\r\n"+details;
    }

    internal Simulation Begin()
    {
        PakFiles.Require(!Blocked && Count>0,"No eligible batch.");
        return new Simulation(this);
    }

    internal sealed class Simulation
    {
        readonly PushPreview plan;
        readonly byte[] memory;
        int cursor;
        bool closed;
        internal Simulation(PushPreview preview)
        {
            plan=preview;
            memory=(byte[])plan.original.Clone();
        }

        internal void Stage(int index,byte[] payload,Action<string,byte[]> fault=null)
        {
            PakFiles.Require(!closed && !plan.Blocked && cursor<plan.Count,"Inactive batch.");
            closed=true; // Any interruption invalidates the simulated session.
            PakFiles.Require(index==plan.targets[cursor] && payload!=null && payload.Length==PakFiles.Size,"Unexpected pack or size.");
            var staged=(byte[])payload.Clone();
            PakFiles.Require(PakFiles.Hash(staged)==plan.expected[index],"Image differs from reviewed revision.");
            int offset=CardSnapshot.Start+index*PakFiles.Size;
            for(int p=0;p<staged.Length;p++) memory[offset+p]=255;
            if(fault!=null) fault("erase",memory);
            for(int p=0;p<staged.Length;p+=256) {
                Buffer.BlockCopy(staged,p,memory,offset+p,256);
                if(fault!=null) fault("program",memory);
            }
            if(fault!=null) fault("verify",memory);
            PakFiles.Require(staged.SequenceEqual(memory.Skip(offset).Take(staged.Length)),"Simulated readback failed.");
            cursor++;
            closed=false;
        }

        internal void Verify()
        {
            PakFiles.Require(!closed,"Session expired.");
            closed=true;
            PakFiles.Require(cursor==plan.Count && memory.Take(CardSnapshot.Start).SequenceEqual(plan.original.Take(CardSnapshot.Start)),
                "Incomplete batch or changed metadata.");
            for(int i=0;i<45;i++) {
                var bytes=new byte[PakFiles.Size];
                Buffer.BlockCopy(memory,CardSnapshot.Start+i*bytes.Length,bytes,0,bytes.Length);
                PakFiles.Require(PakFiles.Hash(bytes)==plan.expected[i],"Readback mismatch at "+PakFiles.Name(i));
            }
        }
    }
}
