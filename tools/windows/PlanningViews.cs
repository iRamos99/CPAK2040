using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Edge=System.Windows.Controls.Dock;
using Forms=System.Windows.Forms;

internal abstract class PlanningPreview : Forms.Form
{
    internal readonly DockPanel Root;
    protected readonly StackPanel Actions=DialogUI.Bar();
    protected PlanningPreview(Desk desk,string title,string subject,string hint,int height,bool editable)
    {
        Text="CPAK2040   /   "+title;
        MinimumSize=new System.Drawing.Size(760,Math.Min(height,445));
        Root=DialogUI.Host(desk,this,920,height);
        var header=new DockPanel();
        DialogUI.AddTo(header,DialogUI.Txt(editable?"OFFLINE PROJECT":"PREVIEW ONLY",editable?"Blue":"Warn",12,true),Edge.Right);
        DialogUI.AddTo(header,DialogUI.Txt(title+"     /     ","Ink",17,true),Edge.Left);
        header.Children.Add(DialogUI.Txt(subject,"Blue",16,true));
        DialogUI.AddTo(Root,DialogUI.Box(header,false));
        var footer=new DockPanel();
        DialogUI.Command(Actions,"Close",Close);
        DialogUI.AddTo(footer,Actions,Edge.Right);
        footer.Children.Add(DialogUI.Txt(hint,"Muted",13));
        DialogUI.AddTo(Root,DialogUI.Box(footer,false),Edge.Bottom);
        Root.PreviewKeyDown+=(s,e)=>{ if(e.Key==Key.Escape) { e.Handled=true; Close(); } };
    }
    protected static Border Card(UIElement child)
    {
        var card=DialogUI.Box(child);
        card.Margin=new Thickness(16,14,16,0);
        return card;
    }
}

internal sealed class ConsolidationPreview : PlanningPreview
{
    readonly Collection45 backup;
    readonly PackFile source;
    readonly StackPanel results=new StackPanel();
    readonly ScrollViewer scroll=new ScrollViewer {VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    readonly TextBlock count=DialogUI.Txt("","Blue",13,true);
    readonly TextBox rules;
    readonly Button stage;
    string reviewed;
    internal readonly TextBox Pages,Slots;
    internal int Placed {get; private set;}

    internal ConsolidationPreview(Desk desk,Collection45 backup,PackFile source)
        :base(desk,"Consolidate notes",source.Name,"Only placed notes move. Save separately after reviewing the staged changes.",555,backup.Project!=null)
    {
        this.backup=backup;
        this.source=source;
        stage=DialogUI.Command(Actions,"Stage moves",()=>{
            try {
                desk.StageMoves(source,Int32.Parse(Pages.Text),Int32.Parse(Slots.Text),rules.Text,reviewed);
                Close();
            } catch(InvalidDataException ex) { count.Text=ex.Message; stage.IsEnabled=false; }
        },"",false,"Primary");
        var options=new StackPanel();
        var line=new DockPanel();
        var commands=DialogUI.Bar();
        DialogUI.Command(commands,"Preview",Preview,"\uE7B3",true,"Primary");
        DialogUI.AddTo(line,commands,Edge.Right);
        var bar=DialogUI.Bar();
        Pages=Reserve(bar,"Reserve pages",123);
        Slots=Reserve(bar,"Reserve notes",16);
        line.Children.Add(bar);
        options.Children.Add(line);
        var help=DialogUI.Txt("Allowed destinations (optional)     /     GAMEHEX=F01P02,F01P03     ·     Separate rules with semicolons.","Muted",13);
        help.Margin=new Thickness(0,12,0,6);
        options.Children.Add(help);
        rules=Input("Allowed destinations","");
        options.Children.Add(rules);
        DialogUI.AddTo(Root,Card(options));
        var panel=new DockPanel();
        var heading=new DockPanel {Margin=new Thickness(0,0,0,10)};
        DialogUI.AddTo(heading,count,Edge.Right);
        heading.Children.Add(DialogUI.Txt("SUGGESTED MOVES","Ink",12,true));
        DialogUI.AddTo(panel,heading);
        scroll.Content=results;
        panel.Children.Add(scroll);
        var card=Card(panel);
        card.Margin=new Thickness(16,14,16,14);
        Root.Children.Add(card);
        Root.PreviewKeyDown+=(s,e)=>{ if(e.Key==Key.Enter && e.OriginalSource is TextBox) { e.Handled=true; Preview(); } };
        Preview();
    }
    TextBox Input(string label,string initial)
    {
        var input=new TextBox {Text=initial,Padding=new Thickness(7,5,7,5)};
        System.Windows.Automation.AutomationProperties.SetName(input,label);
        input.SetResourceReference(Control.BackgroundProperty,"Raised");
        input.SetResourceReference(Control.ForegroundProperty,"Ink");
        input.SetResourceReference(Control.BorderBrushProperty,"Line");
        input.SetResourceReference(TextBox.CaretBrushProperty,"Ink");
        input.TextChanged+=delegate { results.Children.Clear(); count.Text="Preview to update"; stage.IsEnabled=false; };
        return input;
    }
    TextBox Reserve(StackPanel bar,string title,int max)
    {
        bar.Children.Add(DialogUI.Txt(title,"Ink",13));
        var input=Input(title,"0");
        input.Width=48;
        input.Margin=new Thickness(0);
        input.ToolTip="0–"+max;
        Action<int> step=delta=>{
            int value;
            if(!Int32.TryParse(input.Text,out value)) value=0;
            value=Math.Min(max,Math.Max(0,value));
            input.Text=Math.Max(0,Math.Min(max,value+delta)).ToString();
        };
        DialogUI.Command(bar,"−",()=>step(-1)).Margin=new Thickness(8,0,4,0);
        bar.Children.Add(input);
        DialogUI.Command(bar,"+",()=>step(1)).Margin=new Thickness(4,0,20,0);
        input.PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.Up || e.Key==Key.Down) { step(e.Key==Key.Up?1:-1); e.Handled=true; }
        };
        return input;
    }
    static Grid Row(string[] values,bool header,bool blocked=false)
    {
        var grid=DialogUI.Columns(9,27,23,10,31);
        if(header) grid.SetResourceReference(Panel.BackgroundProperty,"Raised");
        for(int i=0;i<values.Length;i++) {
            var text=DialogUI.Txt(values[i],header?"Muted":i==4?(blocked?"Warn":"Blue"):"Ink",13,!header && i==1);
            text.Margin=new Thickness(9,8,9,8);
            DialogUI.Cell(grid,i,text);
        }
        return grid;
    }
    internal void Preview()
    {
        results.Children.Clear();
        scroll.ScrollToTop();
        Placed=0;
        stage.IsEnabled=false;
        count.Text="";
        try {
            int pages,slots;
            PakFiles.Require(Int32.TryParse(Pages.Text,out pages) && pages>=0 && pages<=123,"Reserve 0 to 123 pages.");
            PakFiles.Require(Int32.TryParse(Slots.Text,out slots) && slots>=0 && slots<=16,"Reserve 0 to 16 notes.");
            var excluded=new List<string>();
            int total=0;
            results.Children.Add(Row(new[]{"Slot","Note","Game / company","Pages","Destination"},true));
            reviewed=Desk.Consolidate(backup,source,pages,slots,rules.Text,(note,target,reason)=>{
                total++;
                if(target!=null) Placed++;
                results.Children.Add(Row(new[]{note.Slot.ToString("00"),note.Title,note.Game,note.Pages.ToString(),
                    target??"Unplaced · "+reason},false,target==null));
            },excluded);
            stage.IsEnabled=backup.Project!=null && Placed>0;
            count.Text=total==0?"Source pack is empty":Placed+" of "+total+" placed";
            var info=DialogUI.Txt("P09 and other folders are reserved."+
                (excluded.Count==0?"":"    Excluded   "+String.Join(", ",excluded)),"Muted",13);
            info.Margin=new Thickness(8,14,8,8);
            results.Children.Add(info);
        } catch(InvalidDataException ex) {
            results.Children.Clear();
            results.Children.Add(DialogUI.Txt(ex.Message,"Warn"));
        }
    }
}

internal sealed class LayoutPreview : PlanningPreview
{
    readonly OfflineLayout layout;
    readonly Button stage;
    readonly bool editable;
    readonly string folderName;
    readonly Grid diagram=DialogUI.Columns(1,1,1,1,1,1,1,1,1);
    readonly TextBlock detail=DialogUI.Txt("","Ink",15,true);
    readonly TextBlock message=DialogUI.Txt("","Warn",13);
    internal readonly Button Merge,Split;
    int selected;
    internal LayoutPreview(Desk desk,PackFile[] folder,int initial)
        :base(desk,"Edit layout",folder[0].Name.Substring(0,3),"Save the layout before pushing it to a Pico with Phase 6 USB firmware.",470,
            desk.Backup!=null && desk.Backup.Project!=null && desk.Backup.Trusted)
    {
        folderName=folder[0].Name.Substring(0,3);
        layout=new OfflineLayout(folder);
        editable=desk.Backup!=null && desk.Backup.Project!=null && desk.Backup.Trusted;
        selected=Math.Min(initial,layout.Count-1);
        stage=DialogUI.Command(Actions,"Stage layout…",()=>{
            try {
                var changes=layout.Edits();
                if(!Review(desk,changes)) return;
                desk.StageLayout(layout);
                Close();
            } catch(InvalidDataException ex) { message.Text=ex.Message; }
        },"",false,"Primary");
        var panel=new StackPanel();
        var head=new DockPanel();
        DialogUI.AddTo(head,DialogUI.Txt("P09  ·  Fixed compatibility pack","Violet",13),Edge.Right);
        head.Children.Add(DialogUI.Txt("PROPOSED PACKS     /     9 × 32 KiB","Ink",12,true));
        panel.Children.Add(head);
        diagram.Margin=new Thickness(0,14,0,15);
        panel.Children.Add(diagram);
        var bar=DialogUI.Bar();
        Merge=DialogUI.Command(bar,"Merge right",()=>{
            try { layout.Merge(selected); Draw(); }
            catch(InvalidDataException ex) { message.Text=ex.Message; }
        },"\uE72A",true,"Primary");
        Split=DialogUI.Command(bar,"Split last unit",()=>{
            try { layout.Split(selected); Draw(); }
            catch(InvalidDataException ex) { message.Text=ex.Message; }
        },"\uE8A7");
        panel.Children.Add(bar);
        detail.Margin=new Thickness(3,16,0,6);
        panel.Children.Add(detail);
        panel.Children.Add(message);
        var body=new StackPanel();
        body.Children.Add(Card(panel));
        var note=DialogUI.Txt("Split keeps whole notes on the left where possible. P09 stays fixed. Expanded packs still need N64 testing.","Muted",13);
        note.Margin=new Thickness(19,12,16,10);
        body.Children.Add(note);
        Root.Children.Add(new ScrollViewer {Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        Draw();
    }
    bool Review(Desk desk,Dictionary<PackFile,byte[]> changes)
    {
        using(var dialog=new Forms.Form {Text="Review offline layout",MinimumSize=new System.Drawing.Size(620,380)}) {
            var root=DialogUI.Host(desk,dialog,850,490);
            DialogUI.AddTo(root,DialogUI.Box(DialogUI.Txt("Review layout     /     "+folderName,"Ink",17,true),false));
            var footer=new DockPanel();
            var actions=DialogUI.Bar();
            var cancel=DialogUI.Command(actions,"Cancel",()=>dialog.Close());
            DialogUI.Command(actions,"Stage changes",()=>dialog.DialogResult=Forms.DialogResult.OK,"",true,"Primary");
            DialogUI.AddTo(footer,actions,Edge.Right);
            footer.Children.Add(DialogUI.Txt("One undoable edit. Save separately. The Pico stays unchanged.","Muted",13));
            DialogUI.AddTo(root,DialogUI.Box(footer,false),Edge.Bottom);
            var list=new StackPanel {Margin=new Thickness(16)};
            list.Children.Add(DialogUI.Txt("Logical pack numbers can shift. Review every affected slot before staging.","Warn",14,true));
            foreach(var item in changes.OrderBy(c=>c.Key.Name)) {
                var row=DialogUI.Columns(16,42,42);
                DialogUI.Cell(row,0,DialogUI.Txt(item.Key.Name,"Blue",13,true));
                DialogUI.Cell(row,1,DialogUI.Txt("Before   "+Summary(item.Key.Current),"Muted",13));
                DialogUI.Cell(row,2,DialogUI.Txt("After   "+Summary(item.Value),"Ink",13));
                var box=DialogUI.Box(row);
                box.Margin=new Thickness(0,8,0,0);
                list.Children.Add(box);
            }
            root.Children.Add(new ScrollViewer {Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            dialog.Shown+=delegate { cancel.Focus(); };
            return dialog.ShowDialog(this)==Forms.DialogResult.OK;
        }
    }
    static string Summary(byte[] bytes)
    {
        return (bytes.Length==0?"":bytes.Length/1024+" KiB · ")+Project.PackSummary(bytes);
    }
    void Draw()
    {
        diagram.Children.Clear();
        int start=0;
        for(int i=0;i<=layout.Count;i++) {
            int index=i;
            bool fixedPack=i==layout.Count;
            int width=fixedPack?1:layout.Width(i);
            string name=fixedPack?"P09":"P0"+(i+1);
            var stack=new StackPanel();
            var caption=DialogUI.Txt(name,fixedPack?"Violet":i==selected?"Blue":"Ink",14,true);
            caption.HorizontalAlignment=HorizontalAlignment.Center;
            stack.Children.Add(caption);
            var size=DialogUI.Txt((width*32)+" KiB","Muted",13);
            size.HorizontalAlignment=HorizontalAlignment.Center;
            size.Margin=new Thickness(0,5,0,0);
            stack.Children.Add(size);
            var tile=new Button {Content=stack,Height=75,Padding=new Thickness(2),Focusable=!fixedPack,
                ToolTip=fixedPack?"P09 is always 32 KiB":"Select "+name};
            System.Windows.Automation.AutomationProperties.SetName(tile,name+" "+width*32+" KiB");
            if(fixedPack || i==selected) {
                tile.SetResourceReference(Control.BackgroundProperty,fixedPack?"Purple":"Selection");
                tile.SetResourceReference(Control.BorderBrushProperty,fixedPack?"Violet":"Blue");
            }
            if(!fixedPack) tile.Click+=delegate { selected=index; Draw(); };
            else tile.IsHitTestVisible=false;
            Grid.SetColumnSpan(tile,width);
            DialogUI.Cell(diagram,start,tile);
            start+=width;
        }
        int first=layout.Start(selected), units=layout.Width(selected);
        detail.Text="P0"+(selected+1)+"    /    "+(units==1?"Unit "+(first+1):"Units "+(first+1)+"–"+(first+units))+
            "    /    "+layout.Describe(selected);
        Split.IsEnabled=units>1;
        string reason=layout.MergeStatus(selected);
        Merge.IsEnabled=reason=="";
        message.Text=Merge.IsEnabled?"Merge with the next pack or select another pack.":reason;
        message.SetResourceReference(TextBlock.ForegroundProperty,Merge.IsEnabled?"Muted":"Warn");
        stage.IsEnabled=editable && layout.Changed;
    }
}
