using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Documents;
using Edge=System.Windows.Controls.Dock;
using Forms=System.Windows.Forms;

// Share the Studio resources and keep native modal ownership for file pickers,
// recovery, busy guards and the existing USB transaction.
internal sealed partial class MaintenanceWindow
{
    DockPanel view;

    string captured;
    bool pushVerified,transferStarted;
    void SetupView(bool startPush)
    {
        Text="CPAK2040   /   Manage device";
        MinimumSize=new System.Drawing.Size(790,480);
        view=DialogUI.Host(desk,this,1000,620);
        Shown+=delegate { if(startPush) Push(); else RefreshDevice(); };
    }
    void ShowBusy(string message)
    {
        view.Children.Clear();
        var status=DialogUI.Txt(message,"Blue",16,true);
        status.HorizontalAlignment=HorizontalAlignment.Center;
        view.Children.Add(status);
    }
    async Task ReadDevice(bool verify,bool requireSame=false)
    {
        var prior=card;
        card=null;
        folder=null;
        var read=await Task.Run((Func<CardSnapshot>)CardSnapshot.Capture);
        bool changedSession=prior!=null && (prior.Board!=read.Board || prior.Session!=read.Session);
        var saved=await Task.Run(()=>read.Save(recovery));
        if(requireSame && changedSession) throw new IOException("USB session changed. Refresh and review this Pico first.");
        BindCapture(read,saved);
        captured=DateTime.Now.ToString("T");
        if(verify && open!=null && open.Project!=null) Pairing.VerifyMatch(read,Saved());
    }
    async void RefreshDevice(bool preview=false)
    {
        if(busy) return;
        busy=true;
        try {
                ShowBusy(preview?"Simulating push…":"Reading and verifying the device…");
            await ReadDevice(!preview,preview);
            string result=null;
            if(preview) {
                PakFiles.Require(!card.PendingBatch,"Finish recovery before previewing a push.");
                var simulation=new PushPreview(card,Saved(),folder);
                var live=await Task.Run((Func<CardSnapshot>)CardSnapshot.Capture);
                result=simulation.Run(live,Saved()).Split('\r','\n')[0];
            }
            RenderDevice(result);
        } catch(Exception ex) { Failed(ex.Message); }
        finally { busy=false; }
    }
    void Failed(string message)
    {
        card=null;
        view.Children.Clear();
        var panel=new StackPanel { VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,MaxWidth=650 };
        panel.Children.Add(DialogUI.Txt(message,"Warn",15,true));
        var retry=DialogUI.Command(panel,"Refresh and compare",()=>RefreshDevice());
        retry.Margin=new Thickness(0,18,0,0);
        view.Children.Add(panel);
    }
    void FinishPush()
    {
        try {
            if(card==null) {
                Failed(transferStarted?"Verification pending. Reconnect and refresh to verify all packs. Do not repeat the push.":
                    "Could not prepare a verified capture. Check the connection and refresh. No write was sent.");
                return;
            }
            if(pushVerified) captured=DateTime.Now.ToString("T");
            RenderDevice(pushVerified?"Push verified. All packs, selection and layout match.":null);
        } catch(Exception ex) { Failed(ex.Message); }
    }
    void RunLocal(Action action)
    {
        if(busy) return;
        try { action(); if(!IsDisposed && Visible) RenderDevice(); }
        catch(Exception ex) { Forms.MessageBox.Show(this,ex.Message,Text,Forms.MessageBoxButtons.OK,Forms.MessageBoxIcon.Warning); }
        finally { UseWaitCursor=false; }
    }
    void OpenOther()
    {
        using(var picker=new Forms.FolderBrowserDialog {Description="Open a project for this Pico"}) {
            if(picker.ShowDialog(this)!=Forms.DialogResult.OK) return;
            var other=new Collection45(picker.SelectedPath);
            var link=other.Trusted && other.Project!=null?Pairing.Load(other.Project):null;
            PakFiles.Require(link!=null && link.Board==card.Board,"Choose a project paired with this Pico.");
            CreatedFolder=other.Folder;
            DialogResult=Forms.DialogResult.OK;
        }
    }
    void Rename()
    {
        var project=Saved().Project;
        var pair=Pairing.Load(project);
        PakFiles.Require(pair!=null && pair.Board==card.Board,"Pair this project first.");
        if(EditAlias(true,project.Folder,"")) Pairing.Bind(Saved().Project,card.Board,alias.Text,false);
    }
    bool EditAlias(bool rename,string project,string previous)
    {
        using(var dialog=new Forms.Form {Text=rename?"Rename device":"Pair project",MinimizeBox=false}) {
            var root=DialogUI.Host(desk,dialog,560,340);
            var input=new TextBox {Text=alias.Text,MaxLength=80,Padding=new Thickness(8),Margin=new Thickness(0,8,0,12)};
            input.SetResourceReference(Control.BackgroundProperty,"Raised");
            input.SetResourceReference(Control.ForegroundProperty,"Ink");
            input.SetResourceReference(Control.BorderBrushProperty,"Line");
            var actions=DialogUI.Bar();
            actions.HorizontalAlignment=HorizontalAlignment.Right;
            DialogUI.Command(actions,"Cancel",()=>dialog.Close()).IsCancel=true;
            DialogUI.Command(actions,rename?"Save name":"Pair project",()=>{
                if(!String.IsNullOrWhiteSpace(input.Text)) dialog.DialogResult=Forms.DialogResult.OK;
                else input.Focus();
            },"",true,"Primary");
            DialogUI.AddTo(root,DialogUI.Box(actions,false),Edge.Bottom);
            var body=new StackPanel {Margin=new Thickness(20)};
            body.Children.Add(DialogUI.Txt("LOCAL DEVICE NAME     /     "+card.Board,"Blue",13,true));
            body.Children.Add(input);
            body.Children.Add(DialogUI.Txt(project,"Ink",14,true));
            body.Children.Add(DialogUI.Txt(rename?"Only this project’s alias will change.":"Pairing records this board locally. The Pico stays unchanged.","Muted"));
            if(previous!="") body.Children.Add(DialogUI.Txt("\n"+previous,"Muted",12));
            root.Children.Add(new ScrollViewer {Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            dialog.Shown+=delegate { input.Focus(); input.SelectAll(); };
            if(dialog.ShowDialog(this)!=Forms.DialogResult.OK) return false;
            alias.Text=input.Text.Trim();
            return true;
        }
    }
    Border Identity(string title,string detail,string name,string subtitle,bool edit)
    {
        var stack=new StackPanel();
        var top=new DockPanel();
        var right=DialogUI.Txt(detail,detail=="Paired"?"Good":detail=="Different Pico"?"Warn":"Muted",13);
        DialogUI.AddTo(top,right,Edge.Right);
        top.Children.Add(DialogUI.Txt(title,"Muted",12,true));
        stack.Children.Add(top);
        var center=new DockPanel {Margin=new Thickness(0,6,0,8)};
        if(edit) {
            var tools=DialogUI.Bar();
            DialogUI.Command(tools,"Rename device",()=>RunLocal(Rename),"\uE70F");
            DialogUI.AddTo(center,tools,Edge.Right);
        }
        var heading=DialogUI.Txt(name,"Ink",20,true);
        heading.ToolTip=name;
        heading.TextWrapping=TextWrapping.NoWrap;
        heading.TextTrimming=TextTrimming.CharacterEllipsis;
        center.Children.Add(heading);
        stack.Children.Add(center);
        stack.Children.Add(DialogUI.Txt(subtitle,"Muted",13));
        return DialogUI.Box(stack);
    }
    static Grid Line(string[] cells,bool heading=false,bool warning=false)
    {
        var row=DialogUI.Columns(16,29,29,26);
        row.SetResourceReference(Panel.BackgroundProperty,heading?"Raised":"Surface");
        for(int i=0;i<cells.Length;i++) {
            var t=DialogUI.Txt(cells[i],heading?"Muted":i==3?(warning?"Warn":"Blue"):"Ink",13,i==0 && !heading);
            t.Margin=new Thickness(12,10,12,10);
            DialogUI.Cell(row,i,t);
        }
        return row;
    }
    static string Description(byte[] bytes)
    {
        string text=Project.PackSummary(bytes);
        return text=="Formatted, empty"?"Empty":text.Replace("Formatted, ","");
    }
    static bool Risk(byte[] bytes)
    {
        return Project.PackSummary(bytes).StartsWith("Check") || bytes.All(x=>x==255);
    }
    static StackPanel Table(CardSnapshot device,Collection45 project,Dictionary<int,CardSnapshot.Difference> changes,bool write)
    {
        var table=new StackPanel();
        table.Children.Add(Line(new[]{"Pack","On Pico",write?"Replacement":"Saved project",write?"Effect":"Source"},true));
        foreach(var pair in changes.OrderBy(p=>p.Key)) {
            var f=project.Files[pair.Key];
            byte[] before=device.Pack(pair.Key);
            string reason=CardSnapshot.Reason(pair.Value);
            string diff=Project.Diff(before,f.Current);
            bool risk=Risk(f.Current);
            var row=Line(new[]{f.Name,Description(before),Description(f.Current),
                write?diff:reason+(f.Locked?" · Locked":"")},false,
                risk || f.Locked || pair.Value!=CardSnapshot.Difference.ProjectOnly);
            row.ToolTip=diff;
            var border=new Border {Child=row,BorderThickness=new Thickness(0,0,0,1)};
            border.SetResourceReference(Border.BorderBrushProperty,"Rule");
            table.Children.Add(border);
        }
        return table;
    }
    internal static Grid Strip(Dictionary<int,CardSnapshot.Difference> changes)
    {
        var strip=DialogUI.Columns(Enumerable.Repeat(1.0,PakFiles.Count).ToArray());
        strip.Margin=new Thickness(0,14,0,14);
        for(int i=0;i<PakFiles.Count;i++) {
            CardSnapshot.Difference change;
            bool different=changes.TryGetValue(i,out change);
            var mark=new Border {Height=9,CornerRadius=new CornerRadius(2),
                Margin=new Thickness(1,0,(i+1)%9==0?6:2,0),
                ToolTip=PakFiles.Name(i)+"   "+(different?CardSnapshot.Reason(change):"Matches")};
            mark.SetResourceReference(Border.BackgroundProperty,different?"Blue":"Good");
            mark.Opacity=different?1:.55;
            DialogUI.Cell(strip,i,mark);
        }
        return strip;
    }
    internal void RenderDevice(string notice=null)
    {
        var saved=open!=null && open.Project!=null?Saved():null;
        var link=saved==null?null:Pairing.Load(saved.Project);
        bool paired=link!=null && link.Board==card.Board;
        bool other=link!=null && !paired;
        bool recoveryNeeded=card.PendingBatch;
        bool ready=paired && !recoveryNeeded;
        var changes=paired && !recoveryNeeded?card.Changes(saved,link):new Dictionary<int,CardSnapshot.Difference>();
        bool dirty=changes.Count>0;
        bool layoutChange=saved!=null && !card.Masks.SequenceEqual(CardSnapshot.ProjectMasks(saved));
        bool eligible=ready && dirty && (!layoutChange || card.LayoutWrites) &&
            changes.All(c=>c.Value==CardSnapshot.Difference.ProjectOnly && !saved.Files[c.Key].Locked);
        if(paired) alias.Text=link.Alias;
        else alias.Text="Pico "+card.Board.Substring(12);
        view.Children.Clear();
        var header=new DockPanel();
        var buttons47=DialogUI.Bar();
        DialogUI.Command(buttons47,"Backup as project…",()=>RunLocal(BackupAsProject),"\uE8E5",!recoveryNeeded);
        DialogUI.Command(buttons47,"Refresh and compare",()=>RefreshDevice(),"\uE72C");
        DialogUI.AddTo(header,buttons47,Edge.Right);
        DialogUI.AddTo(header,DialogUI.Txt("Manage device     /     ","Ink",17,true),Edge.Left);
        header.Children.Add(DialogUI.Txt("●  Connected","Good",13));
        DialogUI.AddTo(view,DialogUI.Box(header,false));
        var footer=new DockPanel();
        var actions=DialogUI.Bar();
        DialogUI.Command(actions,"Preview push",()=>RefreshDevice(true),"\uE7B3",ready && dirty);
        DialogUI.Command(actions,recoveryNeeded?"Review recovery…":"Push…",Push,"\uE898",eligible || (paired && recoveryNeeded),"Primary");
        DialogUI.AddTo(footer,actions,Edge.Right);
        var pull=DialogUI.Bar();
        DialogUI.Command(pull,"Pull…",()=>RunLocal(Pull),"\uE896",ready && dirty && !layoutChange);
        footer.Children.Add(pull);
        DialogUI.AddTo(view,DialogUI.Box(footer,false),Edge.Bottom);
        var capture=new DockPanel {Margin=new Thickness(18,10,18,10)};
        var browse=DialogUI.Bar();
        DialogUI.Command(browse,"Open capture folder",()=>RunLocal(()=>System.Diagnostics.Process.Start("explorer.exe","\""+folder+"\"")),"\uE8B7").ToolTip=folder;
        DialogUI.AddTo(capture,browse,Edge.Right);
        var stamp=DialogUI.Txt("✓  Capture verified    "+captured+"     /     Layout "+card.Generation+" · "+card.LogicalCount+" packs","Good",13);
        stamp.ToolTip=folder;
        capture.Children.Add(stamp);
        DialogUI.AddTo(view,capture,Edge.Bottom);
        var info=DialogUI.Columns(1,1);
        info.Margin=new Thickness(16,16,16,12);
        var physical=Identity("PHYSICAL PICO","Active   "+card.ActiveName,alias.Text,
            card.Board+"    /    "+(card.LayoutWrites?"Layout-capable unified USB":card.Unified?"4.6 unified":"Legacy maintenance"),paired && !recoveryNeeded);
        physical.Margin=new Thickness(0,0,7,0);
        DialogUI.Cell(info,0,physical);
        var local=Identity("LOCAL PROJECT",other?"Different Pico":paired?"Paired":saved==null?"":"Unpaired",
            saved==null?"No project open":saved.Project.Name,
            saved==null?"Open a project or back up this Pico.":"Saved revision   "+System.Text.Encoding.ASCII.GetString(saved.Project.Head,0,8)+
                "    /    "+saved.Files.Count(f=>!f.Inactive)+" packs",false);
        local.Margin=new Thickness(7,0,0,0);
        DialogUI.Cell(info,1,local);
        DialogUI.AddTo(view,info);
        var panel=new DockPanel();
        var title=new DockPanel();
        if(paired) DialogUI.AddTo(title,DialogUI.Txt((45-changes.Count)+" match      /      "+changes.Count+" different",dirty?"Blue":"Good",13),Edge.Right);
        title.Children.Add(DialogUI.Txt("PACK COMPARISON","Ink",12,true));
        DialogUI.AddTo(panel,title);
        if(paired) DialogUI.AddTo(panel,Strip(changes));
        var content=new StackPanel();
        if(recoveryNeeded) notice="Recovery required. Open the original paired revision to review the interrupted batch.";
        else if(ready && dirty && !eligible && notice==null) notice="Push blocked. Review device changes, conflicts and locks before writing.";
        if(notice!=null) {
            var note=DialogUI.Txt(notice,recoveryNeeded || (dirty && !eligible)?"Warn":"Good",14,true);
            note.Margin=new Thickness(0,6,0,12);
            content.Children.Add(note);
        }
        if(paired && dirty) content.Children.Add(Table(card,saved,changes,false));
        else if(!paired) {
            var text=DialogUI.Txt(other?"This project belongs to "+link.Board+". Its pairing will stay intact.":
                saved==null?"Open a paired project or use Backup as project.":"Pair this project to establish a verified comparison.","Muted");
            text.Margin=new Thickness(0,25,0,15);
            content.Children.Add(text);
            var choices=DialogUI.Bar();
            DialogUI.Command(choices,"Open project…",()=>RunLocal(OpenOther),"\uE8E5");
            if(other) DialogUI.Command(choices,"Clone for this Pico…",()=>RunLocal(()=>CreateFromDevice(Saved())),"\uE8C8",!recoveryNeeded);
            else if(saved!=null) DialogUI.Command(choices,"Pair project…",()=>RunLocal(Pair),"\uE71B",!recoveryNeeded,"Primary");
            content.Children.Add(choices);
        } else if(!recoveryNeeded) {
            var verified=DialogUI.Txt("All "+card.LogicalCount+" packs match","Good",19,true);
            verified.HorizontalAlignment=HorizontalAlignment.Center;
            verified.Margin=new Thickness(0,30,0,0);
            content.Children.Add(verified);
        }
        panel.Children.Add(new ScrollViewer {Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var frame=DialogUI.Box(panel);
        frame.Margin=new Thickness(16,0,16,0);
        view.Children.Add(frame);
    }
    int[] SelectPull(Dictionary<int,CardSnapshot.Difference> changes)
    {
        using(var dialog=new Forms.Form {Text="Pull from Pico",MinimumSize=new System.Drawing.Size(620,360)}) {
            var root=DialogUI.Host(desk,dialog,800,490);
            DialogUI.AddTo(root,DialogUI.Box(DialogUI.Txt("Pull from verified capture    /    "+card.Board,"Ink",16,true),false));
            var actions=DialogUI.Bar();
            actions.HorizontalAlignment=HorizontalAlignment.Right;
            DialogUI.Command(actions,"Cancel",()=>dialog.Close());
            var choices=new Dictionary<int,CheckBox>();
            var stage=DialogUI.Command(actions,"Stage selected packs",()=>dialog.DialogResult=Forms.DialogResult.OK,"",false,"Primary");
            DialogUI.AddTo(root,DialogUI.Box(actions,false),Edge.Bottom);
            var hint=DialogUI.Txt("Checked packs replace whole local images, including blank or damaged data. Review and undo before saving. The Pico stays unchanged.","Warn");
            hint.Margin=new Thickness(16);
            DialogUI.AddTo(root,hint);
            var list=new StackPanel();
            foreach(var change in changes.OrderBy(c=>c.Key)) {
                var f=open.Files[change.Key];
                var check=new CheckBox {IsEnabled=!f.Locked,Margin=new Thickness(14,9,14,9),
                    IsChecked=!f.Locked && change.Value==CardSnapshot.Difference.DeviceOnly,
                    Content=DialogUI.Txt(f.Name+"    /    "+CardSnapshot.Reason(change.Value)+"    /    "+
                        (f.Locked?"Locked":Project.Diff(f.Current,card.Pack(change.Key))))};
                choices.Add(change.Key,check);
                check.Click+=delegate { stage.IsEnabled=choices.Values.Any(c=>c.IsChecked==true); };
                list.Children.Add(check);
            }
            stage.IsEnabled=choices.Values.Any(c=>c.IsChecked==true);
            root.Children.Add(new ScrollViewer {Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            if(dialog.ShowDialog(this)!=Forms.DialogResult.OK) return null;
            return choices.Where(c=>c.Value.IsChecked==true).Select(c=>c.Key).ToArray();
        }
    }
    bool ReviewWrite(Collection45 saved,bool resume)
    {
        using(var dialog=new Forms.Form {Text=resume?"Resume interrupted batch":"Confirm physical write",MinimumSize=new System.Drawing.Size(700,490)}) {
            BuildReview(dialog,saved,resume);
            return dialog.ShowDialog(this)==Forms.DialogResult.Yes;
        }
    }
    void BuildReview(Forms.Form dialog,Collection45 saved,bool resume)
    {
        var root=DialogUI.Host(desk,dialog,840,580);
        var link=Pairing.Load(saved.Project);
        PakFiles.Require(link!=null && link.Board==card.Board,"Pairing changed. Refresh before writing.");
        var changes=card.Changes(saved,link);
        bool risky=changes.Keys.Any(i=>Risk(saved.Files[i].Current));
        DialogUI.AddTo(root,DialogUI.Box(DialogUI.Txt("⚠   "+dialog.Text,"Warn",18,true),false));
        var actions=DialogUI.Bar();
        actions.HorizontalAlignment=HorizontalAlignment.Right;
        var cancel=DialogUI.Command(actions,"Cancel",()=>dialog.Close());
        cancel.IsCancel=true;
        DialogUI.Command(actions,resume?"Resume on this Pico":"Write to this Pico",()=>dialog.DialogResult=Forms.DialogResult.Yes,"\uE898",true,"Danger");
        DialogUI.AddTo(root,DialogUI.Box(actions,false),Edge.Bottom);
        var info=DialogUI.Columns(1,1);
        info.Margin=new Thickness(16,12,16,12);
        var origin=Identity("SAVED PROJECT","",saved.Project.Name,System.Text.Encoding.ASCII.GetString(saved.Project.Head,0,8),false);
        origin.Margin=new Thickness(0,0,10,0);
        DialogUI.Cell(info,0,origin);
        DialogUI.Cell(info,1,Identity("DESTINATION","",link.Alias,card.Board,false));
        DialogUI.AddTo(root,info);
        var summary=new StackPanel {Margin=new Thickness(16,8,16,14)};
        var masks=CardSnapshot.ProjectMasks(saved);
        summary.Children.Add(DialogUI.Txt(changes.Count+" logical entries differ    /    Active "+card.ActiveName+" → "+
            PakFiles.Name(CardSnapshot.Owner(masks,card.Selected)),"Ink",14,true));
        if(!masks.SequenceEqual(card.Masks)) summary.Children.Add(DialogUI.Txt(
            "Folder masks    "+PushPreview.Masks(card.Masks)+" → "+PushPreview.Masks(masks),"Ink",14));
        var warning=DialogUI.Txt((risky?"A replacement is blank or unreadable. Existing saves may be lost.\n":"")+
            "This changes the physical Pico. Keep USB connected through verification. Power loss can leave a partial write.","Warn",14,true);
        warning.Margin=new Thickness(0,9,0,9);
        summary.Children.Add(warning);
        summary.Children.Add(DialogUI.Txt("Verified recovery copy    "+folder,"Muted",12));
        DialogUI.AddTo(root,summary,Edge.Bottom);
        root.Children.Add(new ScrollViewer {Content=Table(card,saved,changes,true),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(16,0,16,0)});
        dialog.Shown+=delegate { cancel.Focus(); };
    }
}
