using System;
using System.Drawing;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class MaintenanceWindow : Form
{
    readonly Collection45 open;
    readonly TextBox alias=new TextBox { Width=240, MaxLength=80 };
    readonly TextBox report=new TextBox { Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,
        Dock=DockStyle.Fill,BackColor=Color.White };
    readonly FlowLayoutPanel buttons=new FlowLayoutPanel { Dock=DockStyle.Bottom,Height=52 };
    readonly string recovery=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CPAK2040","Captures");
    CardSnapshot card;
    internal Dictionary<PackFile,byte[]> Pulled;
    string folder;

    readonly Desk desk;
    internal Collection45 CloneSource {get; private set;}
    internal string CreatedFolder;

    internal MaintenanceWindow(Desk desk,Collection45 backup,bool projectTools=false,bool startPush=false)
    {
        this.desk=desk;

        open=backup;
        Text=projectTools?"CPAK2040   /   Project backup and restore":"CPAK2040   /   Maintenance";
        Font=new Font("Segoe UI",10);
#if CPAK_STUDIO
        if(!projectTools && desk.DeviceTheme!=null) {
            SetupView(startPush);
            return;
        }
#endif
        ClientSize=new Size(960,540);
        buttons.AutoScroll=true;
        buttons.WrapContents=false;
        StartPosition=FormStartPosition.CenterParent;
        Padding=new Padding(12);
        var header=new FlowLayoutPanel { Dock=DockStyle.Top,Height=75 };
        header.Controls.Add(new Label {Text="One hold for unified USB, three for legacy   •   Standalone Pico only   •   Confirm all writes",
            Width=760,Height=30});
        header.Controls.Add(new Label {Text="Device alias",Width=100,Height=30});
        header.Controls.Add(alias);
        Controls.Add(report);
        Controls.Add(header);
        Controls.Add(buttons);
        Add("Capture / compare",CaptureCard);
        Add("Backup as project",BackupAsProject);
        if(!projectTools) Add("Pair / rename",Pair);
        Add("Verify project",Verify);
        if(!projectTools) Add("Pull...",Pull);
        Add("Preview push",PreviewPush);
        Add("Push...",Push);
        if(projectTools) {
            report.Text="Back up this Pico\r\nChoose Backup as project to create a verified local copy.\r\n\r\n"+
                "Restore from a paired project\r\nOpen the project and save any revision you want to restore. Choose Preview push to review the differences. "+
                "Push requires confirmation and a verified common revision.\r\n\r\n"+
                "For a single raw MPK restore, enter restore mode on the Pico.";
            return;
        }
        report.Text="Choose Capture / compare to save and verify a local copy of the entire flash.\r\n"+
            "Open a saved project before entering maintenance to compare, pair or verify it.";
    }
    void Add(string name,Action action)
    {
        var b=new Button { Text=name,AutoSize=true,Height=36 };
        b.Click+=delegate {
            try { UseWaitCursor=true; action(); }
            catch(Exception e) { MessageBox.Show(this,e.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning); }
            finally { UseWaitCursor=false; }
        };
        buttons.Controls.Add(b);
    }
    Collection45 Saved()
    {
        PakFiles.Require(open!=null && open.Trusted && open.Project!=null,"Open a verified project first.");
        var current=new Collection45(open.Folder);
        PakFiles.Require(current.Trusted && current.Project!=null && current.Project.Id==open.Project.Id &&
            current.Project.Head.SequenceEqual(open.Project.Head),"Project changed. Reopen it.");
        return current;
    }
    void CaptureCard()
    {
        card=null;
        alias.Clear();
        report.Text="Reading and verifying flash...";
        report.Refresh();
        var read=CardSnapshot.Capture();
        BindCapture(read,read.Save(recovery));
    }
    void BindCapture(CardSnapshot read,string saved)
    {
        card=read;
        folder=saved;
        report.Text="Board   "+card.Board+"    /    Active   "+card.ActiveName+
            "\r\nCapture format   "+(card.LayoutWrites?"Layout-capable unified USB":card.Unified?"4.6 unified":"4.4A")+
            "   •   Layout "+card.Generation+"   •   "+card.LogicalCount+" packs\r\nVerified capture   "+saved+"\r\n";
        if(card.PendingBatch) report.AppendText("Recovery required. Open the original paired revision and use Push to review a resume.\r\n");
        alias.Text="Pico "+card.Board.Substring(12);
        if(open==null || open.Project==null) return;
        var project=Saved();
        var binding=Pairing.Load(project.Project);
        if(binding!=null) {
            if(binding.Board!=card.Board) {
                report.AppendText("\r\nWrong Pico for this project. Expected "+binding.Board+".");
                return;
            }
            alias.Text=binding.Alias;
        }
        report.AppendText("\r\n"+project.Project.Name+"    /    "+(binding==null?"Unpaired":"Paired")+"\r\n");
        if(!card.PendingBatch) foreach(string line in card.Comparison(project,binding)) report.AppendText(line+"\r\n");
    }
    bool busy;
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if(busy) e.Cancel=true;
    }
    async void Push()
    {
        if(busy) return;
        string originalTitle=Text;
        busy=true;
        buttons.Enabled=false;
        try {
            Saved();
#if CPAK_STUDIO
            if(view!=null) {
                pushVerified=transferStarted=false;
                ShowBusy("Preparing push and verifying the recovery copy…");
                await ReadDevice(true,true);
                var bindingAtReview=Pairing.Load(open.Project);
                if(bindingAtReview==null || bindingAtReview.Board!=card.Board) return;
                if(!card.PendingBatch && card.Differences(Saved()).Length==0) return;
            } else
#endif
            CaptureCard();
            var expected=Saved();
            var sender=new BatchSender(card,expected,folder);
            var before=card;
            using(var hid=new BatchHid()) {
                byte[] hello=hid.Read();
                sender.CheckHello(hello);
                report.Text=sender.Summary;
                UseWaitCursor=false;
#if CPAK_STUDIO
                if(view!=null) {
                    if(!ReviewWrite(expected,sender.Resume)) return;
                    ShowBusy("Checking the device again before writing…");
                } else
#endif
                using(var confirm=new Form {Text="Confirm physical Pico writes",ClientSize=new Size(760,460),
                    StartPosition=FormStartPosition.CenterParent,Font=Font}) {
                    confirm.Controls.Add(new TextBox {Dock=DockStyle.Fill,ReadOnly=true,Multiline=true,
                        ScrollBars=ScrollBars.Vertical,Text=sender.Summary});
                    confirm.Controls.Add(new Label {Dock=DockStyle.Top,Height=54,Text=
                        "This changes the physical card. Keep USB connected until complete. A power cut can leave a partial batch. Keep the recovery copy."});
                    var cancel=new Button {Dock=DockStyle.Bottom,Height=40,Text="Cancel",DialogResult=DialogResult.Cancel};
                    confirm.Controls.Add(new Button {Dock=DockStyle.Bottom,Height=40,Text="Write to this Pico",DialogResult=DialogResult.Yes});
                    confirm.Controls.Add(cancel);
                    confirm.CancelButton=cancel;
                    confirm.AcceptButton=cancel;
                    if(confirm.ShowDialog(this)!=DialogResult.Yes) return;
                }
                CheckCaptureCard();
                var current=Saved();
                var reviewed=new BatchSender(card,current,folder);
                PakFiles.Require(sender.Summary==reviewed.Summary && hello.SequenceEqual(hid.Read()),"Review expired.");
                report.Text="Writing batch. Keep the Pico connected.\r\nRecovery copy   "+folder;
                using(Unified.Lock(before)) {
                    PakFiles.Require(hello.SequenceEqual(hid.Read()),"Device session changed.");
                    card=null;
#if CPAK_STUDIO
                    transferStarted=true;
                    if(view!=null) ShowBusy("Writing packs. Keep USB connected through verification.");
#endif
                    var progress=new Progress<int>(i=>{
                        Text="Writing "+PakFiles.Name(i);
#if CPAK_STUDIO
                        if(view!=null && busy) ShowBusy(Text+"   •   Keep USB connected");
#endif
                    });
                    await System.Threading.Tasks.Task.Run(()=>sender.Send(hello,hid.Exchange,((IProgress<int>)progress).Report));
                }
            }
            if(!before.Unified) {
                report.AppendText("\r\nFirmware checks passed. Verification pending. Reconnect in maintenance mode and use Verify project.");
                return;
            }
            report.AppendText("\r\nFirmware checks passed. Waiting for fresh USB readback. Do not repeat the push.");
            Text="Verifying all packs";
#if CPAK_STUDIO
            if(view!=null) ShowBusy("Waiting for USB to reconnect and verify the layout and packs…");
#endif
            var next=await Unified.Reconnect(before,expected);
            var verified=Saved();
            before.CheckReconnect(next,verified);
            var binding=Pairing.Load(verified.Project);
            PakFiles.Require(binding!=null && binding.Board==next.Board,"Pairing changed. Verification pending.");
            string saved=next.Save(recovery);
            Pairing.Bind(verified.Project,next.Board,binding.Alias,true);
            card=next;
            folder=saved;
            alias.Text=binding.Alias;
#if CPAK_STUDIO
            pushVerified=true;
#endif
            report.AppendText("\r\nVerified all "+next.LogicalCount+" packs, selection and layout.\r\nPost-write capture   "+folder);
        } catch(Exception e) {
            MessageBox.Show(this,e.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
        } finally {
            busy=false;
            Text=originalTitle;
            buttons.Enabled=true;
#if CPAK_STUDIO
            if(view!=null) FinishPush();
#endif
        }
    }

    void PreviewPush()
    {
        Saved();
        CaptureCard();
        PakFiles.Require(!card.PendingBatch,"Use Push to review recovery of the pending batch.");
        var project=Saved();
        var preview=new PushPreview(card,project,folder);
        var live=CardSnapshot.Capture();
        report.Text="PREVIEW ONLY    /    No device writes or pairing updates\r\n"+
            preview.Run(live,Saved());
        report.SelectionStart=0;
        report.ScrollToCaret();
    }
    void CheckCaptureCard()
    {
        PakFiles.Require(card!=null,"Capture the device first.");
        var live=CardSnapshot.Capture();
        PakFiles.Require(live.Board==card.Board && live.Report.SequenceEqual(card.Report) && live.Flash.SequenceEqual(card.Flash),
            "Device changed. Capture again.");
    }
    void BackupAsProject()
    {
        if(card==null) CaptureCard();
        UseWaitCursor=false;
        PakFiles.Require(!card.PendingBatch,"Finish recovery before creating a paired project.");
        CreateFromDevice(null);
    }
    void CreateFromDevice(Collection45 sourceProject)
    {
        bool cloning=sourceProject!=null;
        string dest=desk.ProjectDestination(this,cloning?"Clone for this Pico":"Backup as project",
            cloning?"Start with this Pico, then stage the source packs for review.":"Create and open a local copy paired with this Pico.");
        if(dest==null || !Approve(dest,true)) return;
        UseWaitCursor=true;
        var source=new Collection45(folder);
        PakFiles.Require(card.Differences(source).Length==0,"Local capture changed.");
        CheckCaptureCard();
        if(cloning) {
            var current=Saved();
            PakFiles.Require(current.Project.Id==sourceProject.Project.Id &&
                current.Project.Head.SequenceEqual(sourceProject.Project.Head),"Source changed. Reopen it before cloning.");
        }
        var copy=Project.Create(dest,Path.GetFileName(dest),source);
        PakFiles.Require(card.Differences(copy).Length==0,"Project creation mismatch.");
        Pairing.Bind(copy.Project,card.Board,alias.Text,true);
        CloneSource=sourceProject;
        CreatedFolder=copy.Folder;
        DialogResult=DialogResult.OK;
    }
    bool Approve(string project,bool creating=false)
    {
        PakFiles.Require(alias.Text.Trim().Length>0,"Enter an alias.");
        string warning=Pairing.Previous(card.Board,project);
#if CPAK_STUDIO
        if(view!=null) return EditAlias(false,project,warning);
#endif
        return MessageBox.Show(this,warning+"Pair "+card.Board+" ("+alias.Text+") with\r\n"+project+
            "?\r\n\r\n"+(creating?"This creates and opens a local project. The Pico stays unchanged.":"Only local pairing metadata will change."),Text,MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    }
    void Pair()
    {
        var project=Saved();
        CheckCaptureCard();
        PakFiles.Require(!card.PendingBatch,"Finish recovery before pairing.");
        var binding=Pairing.Load(project.Project);
        PakFiles.Require(binding==null || binding.Board==card.Board,"This project belongs to another device.");
        if(!Approve(project.Folder)) return;
        CheckCaptureCard();
        project=Saved();
        Pairing.Bind(project.Project,card.Board,alias.Text,card.Differences(project).Length==0);
        report.AppendText("\r\nPaired with "+card.Board+" as "+alias.Text+".\r\n");
    }
    void Pull()
    {
        var saved=Saved();
        var binding=Pairing.Load(saved.Project);
        PakFiles.Require(card!=null && binding!=null && binding.Board==card.Board,"Capture and pair the project first.");
        PakFiles.Require(!card.PendingBatch,"Finish recovery before pulling packs.");
        PakFiles.Require(card.Masks.SequenceEqual(CardSnapshot.ProjectMasks(saved)),"Back up as project to pull a different layout.");
        var snapshot=new Collection45(folder);
        PakFiles.Require(card.Differences(snapshot).Length==0,"Saved capture changed.");
        var changes=card.Changes(saved,binding);
        PakFiles.Require(changes.Count>0,"All packs already match.");
#if CPAK_STUDIO
        if(view!=null) {
            int[] selected=SelectPull(changes);
            if(selected==null) return;
            Saved();
            Pulled=card.Pull(open,binding,selected);
            Close();
            return;
        }
#endif
        using(var d=new Form { Text="Pull from local snapshot",Font=Font,ClientSize=new Size(870,480),
            StartPosition=FormStartPosition.CenterParent })
        {
            var list=new ListView {Dock=DockStyle.Fill,CheckBoxes=true,View=View.Details,FullRowSelect=true};
            list.Columns.Add("Pack",120);
            list.Columns.Add("Reason",245);
            list.Columns.Add("Effect on local project",475);
            foreach(var c in changes) {
                var file=open.Files[c.Key];
                var item=new ListViewItem(new[]{file.Name,CardSnapshot.Reason(c.Value),
                    file.Locked?"Locked":Project.Diff(file.Current,card.Pack(c.Key))});
                item.Tag=c.Key;
                item.Checked=!file.Locked && c.Value==CardSnapshot.Difference.DeviceOnly;
                list.Items.Add(item);
            }
            d.Controls.Add(list);
            d.Controls.Add(new Label {Dock=DockStyle.Top,Height=54,Text=
                "Checked packs will replace whole local images, including erased or damaged data. Unchecked packs stay local. Changes are staged for review and undo. The Pico stays read-only."});
            d.Controls.Add(new Button {Dock=DockStyle.Bottom,Height=42,Text="Stage selected device copies",DialogResult=DialogResult.OK});
            if(d.ShowDialog(this)!=DialogResult.OK) return;
            var indexes=list.CheckedItems.Cast<ListViewItem>().Select(item=>(int)item.Tag).ToArray();
            PakFiles.Require(indexes.Length!=0,"No packs selected.");
            Pulled=card.Pull(open,binding,indexes);
            Close();
        }
    }

    void Verify()
    {
        var project=Saved();
        var binding=Pairing.Load(project.Project);
        PakFiles.Require(binding!=null,"Pair the project before recording verification.");
        CaptureCard();
        PakFiles.Require(!card.PendingBatch,"Finish recovery before verification.");
        PakFiles.Require(binding.Board==card.Board,"Wrong Pico.");
        PakFiles.Require(card.Differences(project).Length==0,"Project differs. Verification baseline unchanged.");
        Pairing.Bind(project.Project,card.Board,binding.Alias,true);
        report.AppendText("\r\nVerified the complete project. All 45 images match.\r\n");
    }
}
