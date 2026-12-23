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
        foreach(ListViewItem row in browser.Items) yield return (PackFile)row.Tag;
    }
    static bool Confirm(string text)
    {
        return MessageBox.Show(text,"Pack Manager",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    }
    void CheckOpen(bool left,string path)
    {
        PakFiles.Require(!AllFiles().Any(f=>f.Changed),"Save or undo pending changes first.");
        undo.Clear();
        string other=left ? directory : Backup==null ? null : Backup.Folder;
        if(other!=null) PakFiles.Require(!String.Equals(Path.GetFullPath(path).TrimEnd('\\'),
            other.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase),"Use different folders for the two panes.");
    }
    static void Export(string name,byte[] bytes)
    {
        using(var dialog=new SaveFileDialog {FileName=name,Filter=name.EndsWith(".cpnote")?
            "CPAK note|*.cpnote":"Controller Pak|*.mpk",Title="Choose a new file"})
            if(dialog.ShowDialog()==DialogResult.OK) {
                string dir=Path.GetDirectoryName(dialog.FileName);
                PakFiles.Require(!File.Exists(Path.Combine(dir,"LAYOUT.txt")) &&
                    !File.Exists(Path.Combine(dir,"SHA256SUMS.txt")),"Export outside the managed backup folder.");
                OfflinePack.Save(dialog.FileName,bytes);
            }
    }
    void Writable(Side side)
    {
        PakFiles.Require(side.File!=null && side.File.Problem==null && !side.File.Locked,"Select an unlocked supported pack.");
        if(side==LeftPane) PakFiles.Require(Backup.Trusted,"Backup is in read-only recovery mode.");
        else PakFiles.Require(!File.Exists(Path.Combine(directory,"LAYOUT.txt")) &&
            !File.Exists(Path.Combine(directory,"SHA256SUMS.txt")),"Open managed backups on the left. This directory is read-only.");
    }
    void Stage(PackFile file,byte[] next)
    {
        Apply(new Dictionary<PackFile,byte[]> { { file,next } });
    }
    internal void Apply(Dictionary<PackFile,byte[]> edits)
    {
        edits=edits.Where(x=>!x.Key.Current.SequenceEqual(x.Value)).ToDictionary(x=>x.Key,x=>x.Value);
        if(edits.Count==0) return;
        undo.Push(edits.Keys.ToDictionary(f=>f,f=>f.Current));
        foreach(var change in edits) change.Key.Current=change.Value;
        RefreshAll();
    }
    void Format(Side side)
    {
        Writable(side);
        if(Confirm("Erase all notes and format "+side.File.Name+" (member "+(side.Index+1)+") when you save?"))
            Stage(side.File,side.File.Replace(side.Index,PackFile.Format(),side.File.Current));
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
        Add(browserTools,"New MPK",delegate { Export("Empty.mpk",PackFile.Format()); });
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
