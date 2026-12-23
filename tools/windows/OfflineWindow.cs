using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal sealed class OfflineWindow : Form
{
    readonly ListView packs = Grid(), notes = Grid();
    readonly Label message = new Label { AutoEllipsis=true };
    readonly Button export = new Button(), import = new Button(), plan = new Button();
    readonly NumericUpDown pages = new NumericUpDown { Maximum=123 };
    readonly NumericUpDown slots = new NumericUpDown { Maximum=16 };
    readonly TextBox rules = new TextBox();
    static readonly Color Teal = Color.FromArgb(15,82,88);

    static ListView Grid()
    {
        return new ListView { View=View.Details, FullRowSelect=true, MultiSelect=false,
            HideSelection=false, HeaderStyle=ColumnHeaderStyle.Nonclickable };
    }

    void Put(Control c,int x,int y,int width,int height)
    {
        c.SetBounds(x,y,width,height);
        Controls.Add(c);
    }

    void Caption(string text,int x,int y,int width)
    {
        Put(new Label { Text=text, ForeColor=Color.FromArgb(35,60,70) },x,y,width,25);
    }

    void ActionButton(Button button,string label,int x,int y,int width,Action action)
    {
        button.Text=label;
        button.FlatStyle=FlatStyle.Flat;
        button.FlatAppearance.BorderSize=0;
        button.BackColor=Teal;
        button.ForeColor=Color.White;
        button.EnabledChanged+=delegate {
            button.BackColor=button.Enabled ? Teal : Color.FromArgb(238,242,244);
        };
        button.Click+=delegate {
            try { action(); }
            catch(Exception ex) { MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning); }
        };
        Put(button,x,y,width,37);
    }

    internal OfflineWindow()
    {
        Text="CPAK2040  |  Offline saves";
        Font=new Font("Segoe UI",10);
        BackColor=Color.White;
        ClientSize=new Size(930,570);
        FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=false;
        StartPosition=FormStartPosition.CenterParent;
        Put(new Label { Text="Offline saves", Font=new Font(Font.FontFamily,19,FontStyle.Bold),
            ForeColor=Teal },20,15,340,44);
        ActionButton(new Button(),"Open MPK...",548,16,148,OpenOne);
        ActionButton(new Button(),"Open backup folder...",708,16,202,OpenFolder);
        Caption("Local copies only. Import creates a new MPK. Check a pack to lock it for planning.",20,66,890);
        packs.CheckBoxes=true;
        packs.Columns.Add("Lock / pack",170);
        packs.Columns.Add("Pages",80);
        packs.Columns.Add("Notes",70);
        notes.Columns.Add("Slot",52);
        notes.Columns.Add("Note",205);
        notes.Columns.Add("Game + company",161);
        notes.Columns.Add("Pages",69);
        Put(packs,20,99,354,220);
        Put(notes,390,99,520,220);
        Put(message,20,333,484,52);
        ActionButton(export,"Export note...",518,333,169,Export);
        ActionButton(import,"Import into copy...",699,333,211,Import);
        Put(new Label { Text="Consolidation preview", Font=new Font(Font,FontStyle.Bold), ForeColor=Teal },
            20,389,300,26);
        Caption("Reserve pages",20,432,110);
        Put(pages,134,428,60,29);
        Caption("Reserve notes",216,432,112);
        Put(slots,332,428,58,29);
        ActionButton(plan,"Preview selected pack",694,420,216,Preview);
        Caption("Allowed destinations by game (optional)",20,473,510);
        Put(rules,20,499,890,29);
        Caption("Example   4E5A5A453031=F01P02,F01P03     •     Separate rules with semicolons. P09 is always excluded.",20,536,890);
        packs.SelectedIndexChanged+=delegate { SelectPack(); };
        packs.ItemCheck+=delegate(object sender,ItemCheckEventArgs e) {
            var p=packs.Items[e.Index].Tag as OfflinePack;
            if (p==null || p.Protected) e.NewValue=CheckState.Checked;
        };
        packs.ItemChecked+=delegate { Buttons(); };
        notes.SelectedIndexChanged+=delegate { Buttons(); };
        SelectPack();
    }

    ListViewItem Row { get { return packs.SelectedItems.Count==1 ? packs.SelectedItems[0] : null; } }
    OfflinePack ActivePack { get { return Row==null ? null : Row.Tag as OfflinePack; } }

    void Buttons()
    {
        import.Enabled=ActivePack!=null;
        export.Enabled=import.Enabled && notes.SelectedItems.Count==1;
        plan.Enabled=import.Enabled && !ActivePack.Protected && !Row.Checked &&
            packs.Items.Count>1 && ActivePack.Notes.Count!=0;
    }

    void SelectPack()
    {
        notes.Items.Clear();
        rules.Clear();
        OfflinePack p=ActivePack;
        message.Text=Row==null ? "Open a local MPK or select a pack from a backup." : Row.Tag as string;
        if (p!=null)
        {
            foreach (PakNote n in p.Notes)
                notes.Items.Add(new ListViewItem(new[]{n.Slot.ToString("00"),n.Title,n.Game,n.Pages.ToString()}) { Tag=n });
            message.Text=p.Name+(p.StandardName && p.Protected ? " (P09)" : "")+"   "+(123-p.Used)+" free pages   "+(16-p.Notes.Count)+" free slots"+
                (p.Notes.Count==0 ? "\r\nFormatted pack with no saved notes." : "");
        }
        Buttons();
    }

    void OpenOne()
    {
        using(var picker=new OpenFileDialog { Filter="Controller Pak (*.mpk)|*.mpk" })
            if (picker.ShowDialog(this)==DialogResult.OK) Populate(new[]{picker.FileName});
    }

    void OpenFolder()
    {
        using(var picker=new FolderBrowserDialog { Description="Select a local 45-pack backup" })
        {
            if (picker.ShowDialog(this)!=DialogResult.OK) return;
            OfflinePack.Local(picker.SelectedPath);
            string[] files=Enumerable.Range(0,PakFiles.Count)
                .Select(i=>Path.Combine(picker.SelectedPath,PakFiles.Name(i))).Where(File.Exists).ToArray();
            PakFiles.Require(files.Length>0,"No numbered MPKs found.");
            Populate(files);
        }
    }

    internal void Populate(string[] files)
    {
        packs.Items.Clear();
        foreach (string path in files)
        {
            string id=Path.GetFileNameWithoutExtension(path).ToUpperInvariant();
            try {
                var p=new OfflinePack(id,OfflinePack.Load(path));
                packs.Items.Add(new ListViewItem(new[]{id,p.Used+"/123",p.Notes.Count+"/16"})
                    { Tag=p, Checked=p.Protected });
            }
            catch(Exception ex) {
                packs.Items.Add(new ListViewItem(new[]{id,"Invalid","-"})
                    { Tag=ex.Message, ForeColor=Color.Firebrick, Checked=true });
            }
        }
        packs.Items[0].Selected=true;
        SelectPack();
    }

    void Save(string filter,string filename,byte[] data)
    {
        using(var dialog=new SaveFileDialog { Filter=filter, FileName=filename, Title="Choose a new filename" })
        {
            if (dialog.ShowDialog(this)!=DialogResult.OK) return;
            OfflinePack.Save(dialog.FileName,data);
            MessageBox.Show(this,"Saved and verified a new file.\r\n"+dialog.FileName,Text);
        }
    }

    void Export()
    {
        var note=(PakNote)notes.SelectedItems[0].Tag;
        Save("CPAK note (*.cpnote)|*.cpnote",ActivePack.Name+"-slot"+note.Slot+".cpnote",note.Encode());
    }

    void Import()
    {
        using(var picker=new OpenFileDialog { Filter="CPAK note (*.cpnote)|*.cpnote" })
        {
            if (picker.ShowDialog(this)!=DialogResult.OK) return;
            var note=PakNote.DecodeFile(OfflinePack.Load(picker.FileName));
            Save("Controller Pak (*.mpk)|*.mpk",ActivePack.Name+"-copy.mpk",ActivePack.Insert(note));
        }
    }

    void Preview()
    {
        PakFiles.Require(!Row.Checked,"Unlock the source before planning.");
        var targets=packs.Items.Cast<ListViewItem>().Where(i=>!i.Checked).Select(i=>i.Tag).OfType<OfflinePack>();
        string result=ActivePack.Preview(targets,(int)pages.Value,(int)slots.Value,rules.Text);
        using (var report=new Form { Text=ActivePack.Name+"  |  Preview only - no files changed",
            StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(660,360),Font=Font })
        {
            report.Controls.Add(new TextBox { ReadOnly=true, Multiline=true, ScrollBars=ScrollBars.Vertical,
                Dock=DockStyle.Fill, Text=result, BackColor=Color.White });
            report.ShowDialog(this);
        }
    }
}
