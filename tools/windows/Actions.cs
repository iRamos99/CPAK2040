using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;

internal sealed partial class Desk
{
    IEnumerable<PackFile> AllFiles()
    {
        if(Backup!=null) foreach(var file in Backup.Files) yield return file;
        foreach(var file in local.Values) yield return file;
    }
    static bool Confirm(string text)
    {
        return MessageBox.Show(text,"Pack Manager",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    }
    static void Export(string name,byte[] bytes)
    {
        using(var dialog=new SaveFileDialog {FileName=name,Filter=name.EndsWith(".cpnote")?
            "CPAK note|*.cpnote":"Controller Pak|*.mpk",Title="Choose a new file"})
            if(dialog.ShowDialog()==DialogResult.OK) {
                string dir=Path.GetDirectoryName(dialog.FileName);
                PakFiles.Require(!Managed(dir),"Export outside the managed backup folder.");
                OfflinePack.Save(dialog.FileName,bytes);
            }
    }
    void Writable(Side side)
    {
        PakFiles.Require(side.File!=null && side.File.Problem==null && !side.File.Locked,"Select an unlocked supported pack.");
        if(side==LeftPane) PakFiles.Require(Backup.Trusted && !Project.InHistory(Backup.Folder),"Backup is in read-only recovery mode.");
        else PakFiles.Require(!Managed(directory),"Open managed backups on the left. This directory is read-only.");
    }
    void Stage(PackFile file,byte[] next)
    {
        Apply(new Dictionary<PackFile,byte[]> { { file,next } });
    }
    internal void Apply(Dictionary<PackFile,byte[]> edits,Dictionary<PackFile,bool> settings=null)
    {
        edits=edits.Where(x=>x.Key.Current==null || !x.Key.Current.SequenceEqual(x.Value)).ToDictionary(x=>x.Key,x=>x.Value);
        var step=new Step();
        if(settings!=null) foreach(var setting in settings) {
            step.Locks.Add(setting.Key,setting.Key.Locked);
            setting.Key.Locked=setting.Value;
        }
        if(edits.Count==0 && step.Locks.Count==0) return;
        foreach(var f in edits.Keys) step.Add(f,f.Current);
        undo.Push(step);
        foreach(var change in edits) change.Key.Current=change.Value;
        RefreshAll();
    }
    internal void FormatUnformatted(Func<string,bool> confirm)
    {
        PakFiles.Require(Backup!=null && Backup.Trusted && Backup.Project!=null && !Project.InHistory(Backup.Folder),
            "Open a verified working project first.");
        var targets=Backup.Files.Where(f=>!f.Locked && !f.ContentChanged && f.Problem==null &&
            f.Count==1 && f.Width==1 && f.Current.All(b=>b==255)).ToArray();
        PakFiles.Require(targets.Length>0,"No unlocked, unformatted packs without pending content edits.");
        string names=String.Join("\r\n",targets.GroupBy(f=>f.Name.Substring(0,3))
            .Select(group=>String.Join(", ",group.Select(f=>f.Name))));
        if(!confirm("Format "+targets.Length+" unformatted pack"+(targets.Length==1?"":"s")+" in "+Backup.Project.Name+
            "?\r\n\r\n"+names+"\r\n\r\nOnly erased packs are included. Locked packs and pending content edits are skipped."+
            "\r\nThis stages one undoable change. Save to update the local project. The Pico stays unchanged.")) return;
        Apply(targets.ToDictionary(f=>f,f=>PackFile.Format()));
    }

    void Format(Side side)
    {
        Writable(side);
        if(Confirm("Erase all notes and format "+side.File.Name+" (member "+(side.Index+1)+") when you save?"))
            Stage(side.File,side.File.Replace(side.Index,PackFile.Format(side.File.Width),side.File.Current));
    }
    partial void Setup()
    {
        RightPane.Controller.Items.AddRange(new object[]{"Controller 1","Controller 2","Controller 3","Controller 4"});
        RightPane.Controller.SelectedIndex=0;
        RightPane.Controller.SelectedIndexChanged+=delegate {
            RightPane.Index=RightPane.Controller.SelectedIndex;
            RightPane.ShowPack();
        };
        Add(layoutTools,"Format",delegate { Format(LeftPane); });
        Add(browserTools,"Format",delegate { Format(RightPane); });
        Add(browserTools,"New MPK",NewLocalDialog);
        foreach(var pane in new[]{LeftPane,RightPane})
        {
            Add(pane.Buttons,"Export MPK",delegate {
                PakFiles.Require(pane.File!=null && pane.File.Problem==null,"Choose a supported pack.");
                Export(pane.File.Name+(pane.File.Count==4?"-P"+(pane.Index+1):"")+".mpk",pane.File.Slice(pane.Index));
            });
        }
        Transfers();
        Persistence();
        Planning();
    }
    partial void Transfers();
    partial void Persistence();
    partial void Planning();
    partial void Updated()
    {
        cloneButton.Enabled=Backup!=null && Backup.Trusted;
        historyButton.Enabled=cloneButton.Enabled && Backup.Project!=null;
        if(historyButton.Enabled) {
            leftPath.Text=Backup.Project.Name+"   /   "+Backup.Folder;
            status.Text="Saved revision "+System.Text.Encoding.ASCII.GetString(Backup.Project.Head,0,9)+
                "   |   "+Backup.Files.Count(f=>!f.Inactive)+" packs   |   Device offline";
        }
        undoButton.Enabled=undo.Count>0;
        saveButton.Enabled=AllFiles().Any(f=>f.Changed);
        RightPane.Controller.Visible=RightPane.File!=null && RightPane.File.Count==4;
        status.Text+="    |    "+AllFiles().Count(f=>f.Changed)+" pending files";
        foreach(ListViewItem row in browser.Items)
        {
            var file=(PackFile)row.Tag;
            row.ForeColor=file.Changed ? System.Drawing.Color.RoyalBlue : System.Drawing.Color.Black;
            string text=(file.Changed?"* ":"")+(file.Locked?"[Locked] ":"")+Path.GetFileName(file.PathName);
            if(row.Text!=text) row.Text=text;
        }
    }
}
