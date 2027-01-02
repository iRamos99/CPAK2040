using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

internal sealed partial class Desk
{
    Button historyButton, cloneButton;
    void ProjectButtons()
    {
        Add(toolbar,"New project",delegate { CreateProject(null); });
        cloneButton=Add(toolbar,"Clone",delegate {
            if(ResolvePending()) CreateProject(new Collection45(Backup.Folder));
        });
        historyButton=Add(toolbar,"History",HistoryWindow);
    }
    void CreateProject(Collection45 source)
    {
        if(!ResolvePending()) return;
        string title=source==null?"New project":"Clone saved collection";
        string path=ProjectDestination(this,title,source==null?"45 formatted packs. No device required.":"Independent copy with new identity and history.");
        if(path==null) return;
        var created=Project.Create(path,Path.GetFileName(path),source);
        Open(true,created.Folder);
    }

    internal string ProjectDestination(Form owner,string title,string description)
    {
        using(var choose=new FolderBrowserDialog {Description="Choose the parent directory for a new project folder"})
        using(var d=new Form {Text=title,ClientSize=new Size(570,170),StartPosition=FormStartPosition.CenterParent,Font=Font})
        {
            if(choose.ShowDialog(owner)!=DialogResult.OK) return null;
            var rows=Rows(36,36,40,44);
            rows.Padding=new Padding(6);
            d.Controls.Add(rows);
            rows.Controls.Add(PathLabel("Project and new folder name"),0,0);
            var name=new TextBox { Dock=DockStyle.Fill, MaxLength=120 };
            rows.Controls.Add(name,0,1);
            rows.Controls.Add(PathLabel(description),0,2);
            var bar=Bar();
            rows.Controls.Add(bar,0,3);
            d.AcceptButton=Add(bar,"Create",delegate { d.DialogResult=DialogResult.OK; });
            d.CancelButton=Add(bar,"Cancel",delegate { d.DialogResult=DialogResult.Cancel; });
            if(d.ShowDialog(owner)!=DialogResult.OK) return null;
            string value=name.Text.Trim();
            PakFiles.Require(value.Length>0 && !value.EndsWith(".") && value.IndexOfAny(Path.GetInvalidFileNameChars())<0,
                "Use a valid new folder name.");
            return Path.Combine(choose.SelectedPath,value);
        }
    }

    internal void RestoreRevision(byte[] pointer)
    {
        PakFiles.Require(Backup!=null && Backup.Project!=null && Backup.Trusted &&
            !AllFiles().Any(f=>f.Changed),"Resolve pending edits first.");
        var snapshot=Backup.Project.Read(pointer).Snapshot;
        var edits=new Dictionary<PackFile,byte[]>();
        var locks=new Dictionary<PackFile,bool>();
        for(int i=0;i<45;i++)
        {
            var current=Backup.Files[i];
            var saved=snapshot.Files[i].Current;
            if(current.Locked!=snapshot.Files[i].Locked) locks.Add(current,snapshot.Files[i].Locked);
            if(current.Current.SequenceEqual(saved)) continue;
            PakFiles.Require(!current.Locked,"Unlock "+current.Name+" before restoring.");
            edits.Add(current,saved);
        }
        foreach(var edit in edits) edit.Key.VerifiedRestore=edit.Value;
        Apply(edits,locks);
    }

    static string Compare(Collection45 before,Collection45 after)
    {
        var rows=new List<string>();
        for(int i=0;i<45;i++)
        {
            var a=before.Files[i];
            var b=after.Files[i];
            if(a.Locked!=b.Locked) rows.Add(a.Name+(b.Locked?"    Lock":"    Unlock"));
            if(!a.Current.SequenceEqual(b.Current)) rows.Add(a.Name+"    "+Project.Diff(a.Current,b.Current));
        }
        return rows.Count==0?"No pack differences.":String.Join("\r\n",rows);
    }

    void HistoryWindow()
    {
        if(!ResolvePending()) return;
        var project=Backup.Project;
        using(var dialog=new Form { Text=project.Name+"    /    "+project.Id,Font=Font,ClientSize=new Size(840,530),
            StartPosition=FormStartPosition.CenterParent })
        {
            var rows=Rows(32,-50,36,-50,46);
            rows.Padding=new Padding(8);
            dialog.Controls.Add(rows);
            rows.Controls.Add(PathLabel("Saved revisions    •    Newest first    •    Device verification unavailable offline"),0,0);
            var list=new ListView { Dock=DockStyle.Fill,View=View.Details,MultiSelect=false,FullRowSelect=true,HideSelection=false };
            list.Columns.Add("Revision",115);
            list.Columns.Add("Saved",170);
            list.Columns.Add("Message",480);
            rows.Controls.Add(list,0,1);
            var mode=new CheckBox {Text="Preview restore against current project",Dock=DockStyle.Fill};
            rows.Controls.Add(mode,0,2);
            var details=new TextBox {Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical,BackColor=Color.White};
            rows.Controls.Add(details,0,3);
            var bar=Bar();
            rows.Controls.Add(bar,0,4);
            var pointers=new HashSet<string>();
            byte[] cursor=project.Head;
            while(cursor!=null)
            {
                var r=project.Read(cursor,false);
                PakFiles.Require(pointers.Add(r.Id),"History loop detected.");
                list.Items.Add(new ListViewItem(new[]{(list.Items.Count==0?"* ":"")+r.Id.Substring(0,9),r.When.ToString("g"),r.Message}) {Tag=cursor});
                cursor=r.Parent;
            }
            Func<byte[]> selected=delegate {
                PakFiles.Require(list.SelectedItems.Count==1,"Select a revision.");
                return (byte[])list.SelectedItems[0].Tag;
            };
            var restore=Add(bar,"Stage project restore",delegate {
                if(!mode.Checked) { mode.Checked=true; return; }
                if(!Confirm("Stage this project revision? External files and the Pico will stay unchanged.")) return;
                RestoreRevision(selected());
                dialog.Close();
            });
            var clone=Add(bar,"Clone selected",delegate {
                var source=project.Read(selected()).Snapshot;
                dialog.Close();
                CreateProject(source);
            });
            Add(bar,"Close",dialog.Close);
            Action update=delegate {
                restore.Enabled=clone.Enabled=false;
                details.Clear();
                if(list.SelectedItems.Count==0) return;
                try {
                    var r=project.Read(selected());
                    clone.Enabled=true;
                    if(mode.Checked) details.Text=Compare(Backup,r.Snapshot);
                    else details.Text=r.Parent==null?"Initial project snapshot":Compare(project.Read(r.Parent).Snapshot,r.Snapshot);
                    restore.Enabled=mode.Checked && details.Text!="No pack differences.";
                } catch(Exception error) { details.Text="Cannot verify revision. "+error.Message; }
            };
            list.SelectedIndexChanged+=delegate { update(); };
            mode.CheckedChanged+=delegate { update(); };
            dialog.Shown+=delegate { list.Items[0].Selected=true; update(); };
            dialog.ShowDialog(this);
        }
    }
}
