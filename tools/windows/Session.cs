using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;

internal sealed partial class Desk
{
    readonly Dictionary<string,PackFile> local=new Dictionary<string,PackFile>(StringComparer.OrdinalIgnoreCase);
    static string Canonical(string path)
    {
        return new DirectoryInfo(path).FullName.TrimEnd('\\')+"\\";
    }
    static bool SameFolder(string x,string y)
    {
        return x!=null && y!=null && String.Equals(Canonical(x),Canonical(y),StringComparison.OrdinalIgnoreCase);
    }
    internal static bool Managed(string dir)
    {
        return File.Exists(Path.Combine(dir,"LAYOUT.txt")) || File.Exists(Path.Combine(dir,"SHA256SUMS.txt")) ||
            File.Exists(Path.Combine(dir,"PROJECT.txt")) || Project.InHistory(dir);
    }

    void PickLocal()
    {
        string pref=Path.Combine(Journal.Folder,"local-folder.txt");
        string start=directory;
        if(start==null && File.Exists(pref)) {
            try {
                string candidate=File.ReadAllText(pref);
                OfflinePack.Local(candidate);
                start=candidate;
            } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(InvalidDataException) {}
        }
        string path=new LocalPicker().Pick(Handle,start);
        if(path==null) return;
        Navigate(path);
        try {
            OfflinePack.Local(pref);
            Directory.CreateDirectory(Journal.Folder);
            File.WriteAllText(pref,directory);
        } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(InvalidDataException) {}
    }
    internal void Navigate(string path)
    {
        path=Path.GetFullPath(path);
        bool folder=Directory.Exists(path);
        PakFiles.Require(folder || Path.GetExtension(path).Equals(".mpk",StringComparison.OrdinalIgnoreCase),
            "Choose an MPK or a folder.");
        Open(false,folder?path:Path.GetDirectoryName(path));
        if(!folder) SelectLocal(path);
    }
    internal void SelectLocal(string path)
    {
        var row=browser.Items.Cast<ListViewItem>().FirstOrDefault(r=>String.Equals(((PackFile)r.Tag).PathName,path,StringComparison.OrdinalIgnoreCase));
        PakFiles.Require(row!=null,"File unavailable. Pending changes are still in this session.");
        row.Selected=true;
        row.Focused=true;
        row.EnsureVisible();
    }

    void LoadLocal(string folder)
    {
        var disk=Directory.GetFiles(folder,"*.mpk").Where(f=>Path.GetExtension(f).Equals(".mpk",StringComparison.OrdinalIgnoreCase));
        var active=new HashSet<PackFile>(undo.SelectMany(step=>step.Keys));
        foreach(var item in local.Values.Where(f=>!f.Locked && !f.Changed && !active.Contains(f)).ToArray())
            local.Remove(item.PathName);
        foreach(var path in disk)
            if(!local.ContainsKey(path)) local.Add(path,new PackFile(path));
        directory=folder;
        ShowDirectory();
    }

    void ShowDirectory()
    {
        if(directory==null) return;
        rightPath.Text="LOCAL    "+directory;
        RightPane.File=null;
        browser.BeginUpdate();
        try {
            browser.Items.Clear();
            foreach(var f in local.Values.Where(x=>SameFolder(Path.GetDirectoryName(x.PathName),directory) &&
                (x.Current!=null || x.Problem!=null)).OrderBy(x=>x.PathName))
                browser.Items.Add(new ListViewItem(new[]{Path.GetFileName(f.PathName),
                    f.Current==null?"-":(f.Current.Length/1024)+" KiB",""}) { Tag=f });
        } finally { browser.EndUpdate(); }
        if(browser.Items.Count>0) browser.Items[0].Selected=true;
        RefreshAll();
    }
    internal void NewLocal(string path)
    {
        path=Path.GetFullPath(path);
        OfflinePack.Local(path);
        string folder=Path.GetDirectoryName(path);
        PakFiles.Require(!Managed(folder) && !File.Exists(path) && !local.ContainsKey(path) &&
            Path.GetExtension(path).Equals(".mpk",StringComparison.OrdinalIgnoreCase),"Choose an unused .mpk name outside a project.");
        Open(false,folder);
        var f=new PackFile(path,null);
        local.Add(path,f);
        Apply(new Dictionary<PackFile,byte[]> {{f,PackFile.Format()}});
        ShowDirectory();
        SelectLocal(path);
    }
    void NewLocalDialog()
    {
        using(var d=new SaveFileDialog {Filter="Controller Pak|*.mpk",InitialDirectory=directory,FileName="Empty.mpk"})
            if(d.ShowDialog(this)==DialogResult.OK) NewLocal(d.FileName);
    }

    internal void DiscardAll()
    {
        foreach(var f in AllFiles()) {
            f.Current=f.Original;
            if(f.ProjectMember) f.Locked=f.SavedLock;
        }
        foreach(var key in local.Where(k=>k.Value.Current==null && k.Value.Problem==null).Select(k=>k.Key).ToArray()) local.Remove(key);
        undo.Clear();
        ShowDirectory();
        RefreshAll();
    }
    bool ResolvePending()
    {
        if(!AllFiles().Any(f=>f.Changed)) return true;
        var r=MessageBox.Show(this,"Save all pending changes before continuing?\r\n\r\nYes   Review and save\r\nNo   Discard all changes\r\nCancel   Keep editing",
            Text,MessageBoxButtons.YesNoCancel,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button3);
        if(r==DialogResult.Cancel) return false;
        if(r==DialogResult.Yes) SavePending(); else DiscardAll();
        return !AllFiles().Any(f=>f.Changed);
    }
    static string Summary(PackFile file)
    {
        if(file.Original==null) return "New MPK";
        if(file.Original.Length!=file.Current.Length) return Project.Diff(file.Original,file.Current);
        var changes=new List<string>();
        if(file.LockChanged) changes.Add(file.Locked?"Lock":"Unlock");
        for(int i=0;i<file.Count;i++) {
            var before=file.Count==1?file.Original:file.Original.Skip(i*32768).Take(32768).ToArray();
            var after=file.Slice(i);
            if(before.SequenceEqual(after)) continue;
            string prefix=file.Count==1?"":"Controller "+(i+1)+"   ";
            changes.Add(prefix+Project.Diff(before,after));
        }
        return String.Join("; ",changes);
    }
    bool Review(out string message)
    {
        message="";
#if CPAK_STUDIO
        if(DeviceTheme!=null) {
            using(var dialog=new SaveReview(this,AllFiles().Where(f=>f.Changed).OrderBy(f=>f.PathName).ToArray(),
                f=>Backup!=null && Backup.Project!=null && Backup.Files.Contains(f),Summary)) {
                var result=dialog.ShowDialog(this);
                if(result==DialogResult.Retry) ReturnToFile(dialog.Target);
                message=dialog.Message;
                return result==DialogResult.OK;
            }
        }
#endif
        using(var dialog=new Form { Text="Review pending changes",Font=Font,ClientSize=new Size(850,440),StartPosition=FormStartPosition.CenterParent })
        {
            var rows=Rows(38,-100,32,34,46);
            rows.Padding=new Padding(10);
            dialog.Controls.Add(rows);
            rows.Controls.Add(PathLabel("All listed files will be saved together. Double-click a row to return to that file."),0,0);
            var list=new ListView { Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,MultiSelect=false };
            list.ShowItemToolTips=true;
            list.Columns.Add("File",115);
            list.Columns.Add("Pending edits",480);
            list.Columns.Add("Folder",205);
            foreach(var f in AllFiles().Where(x=>x.Changed).OrderBy(x=>x.PathName))
            {
                string summary=Summary(f);
                list.Items.Add(new ListViewItem(new[]{Path.GetFileName(f.PathName),summary,Path.GetDirectoryName(f.PathName)})
                    {Tag=f,ToolTipText=f.PathName+"\r\n"+summary});
            }
            rows.Controls.Add(list,0,1);
            var input=new TextBox {Dock=DockStyle.Fill,MaxLength=240};
            rows.Controls.Add(PathLabel("Optional revision message for project edits"),0,2);
            rows.Controls.Add(input,0,3);
            var bar=Bar();
            rows.Controls.Add(bar,0,4);
            Add(bar,"Save all",delegate { dialog.DialogResult=DialogResult.OK; });
            Add(bar,"Cancel",delegate { dialog.DialogResult=DialogResult.Cancel; });
            list.DoubleClick+=delegate { if(list.SelectedItems.Count==1) dialog.DialogResult=DialogResult.Retry; };
            var result=dialog.ShowDialog(this);
            if(result==DialogResult.Retry) {
                ReturnToFile((PackFile)list.SelectedItems[0].Tag);
            }
            message=input.Text.Trim();
            return result==DialogResult.OK;
        }
    }
    void ReturnToFile(PackFile file)
    {
        if(Backup!=null && Backup.Files.Contains(file)) { LeftPane.File=file; RefreshAll(); }
        else Navigate(file.PathName);
    }
}
