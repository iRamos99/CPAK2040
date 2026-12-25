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
    protected PlanningPreview(Desk desk,string title,string subject,string hint,int height)
    {
        Text="CPAK2040   /   "+title;
        MinimumSize=new System.Drawing.Size(760,Math.Min(height,445));
        Root=DialogUI.Host(desk,this,920,height);
        var header=new DockPanel();
        DialogUI.AddTo(header,DialogUI.Txt("PREVIEW ONLY","Warn",12,true),Edge.Right);
        DialogUI.AddTo(header,DialogUI.Txt(title+"     /     ","Ink",17,true),Edge.Left);
        header.Children.Add(DialogUI.Txt(subject,"Blue",16,true));
        DialogUI.AddTo(Root,DialogUI.Box(header,false));
        var footer=new DockPanel();
        var bar=DialogUI.Bar();
        DialogUI.Command(bar,"Close",Close);
        DialogUI.AddTo(footer,bar,Edge.Right);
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
    internal readonly TextBox Pages,Slots;
    internal int Placed {get; private set;}

    internal ConsolidationPreview(Desk desk,Collection45 backup,PackFile source)
        :base(desk,"Consolidate notes",source.Name,"Suggestions only. No notes are moved or saved.",555)
    {
        this.backup=backup;
        this.source=source;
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
        input.TextChanged+=delegate { results.Children.Clear(); count.Text="Preview to update"; };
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
        count.Text="";
        try {
            int pages,slots;
            PakFiles.Require(Int32.TryParse(Pages.Text,out pages) && pages>=0 && pages<=123,"Reserve 0 to 123 pages.");
            PakFiles.Require(Int32.TryParse(Slots.Text,out slots) && slots>=0 && slots<=16,"Reserve 0 to 16 notes.");
            var excluded=new List<string>();
            int total=0;
            results.Children.Add(Row(new[]{"Slot","Note","Game / company","Pages","Destination"},true));
            Desk.Consolidate(backup,source,pages,slots,rules.Text,(note,target,reason)=>{
                total++;
                if(target!=null) Placed++;
                results.Children.Add(Row(new[]{note.Slot.ToString("00"),note.Title,note.Game,note.Pages.ToString(),
                    target??"Unplaced · "+reason},false,target==null));
            },excluded);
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
    readonly PackFile[] folder;
    readonly List<int> groups=Enumerable.Repeat(1,8).ToList();
    readonly Grid diagram=DialogUI.Columns(1,1,1,1,1,1,1,1,1);
    readonly TextBlock detail=DialogUI.Txt("","Ink",15,true);
    readonly TextBlock message=DialogUI.Txt("","Warn",13);
    internal readonly Button Merge,Split;
    int selected;
    internal LayoutPreview(Desk desk,PackFile[] folder,int initial)
        :base(desk,"Layout preview",folder[0].Name.Substring(0,3),"Capacity estimates only. Closing discards this preview. No layout is written.",415)
    {
        this.folder=folder;
        selected=Math.Min(initial,7);
        var panel=new StackPanel();
        var head=new DockPanel();
        DialogUI.AddTo(head,DialogUI.Txt("P09  ·  Fixed compatibility pack","Violet",13),Edge.Right);
        head.Children.Add(DialogUI.Txt("PROPOSED PACKS     /     9 × 32 KiB","Ink",12,true));
        panel.Children.Add(head);
        diagram.Margin=new Thickness(0,14,0,15);
        panel.Children.Add(diagram);
        var bar=DialogUI.Bar();
        Merge=DialogUI.Command(bar,"Merge right",()=>{
            groups[selected]+=groups[selected+1];
            groups.RemoveAt(selected+1);
            Draw();
        },"\uE72A",true,"Primary");
        Split=DialogUI.Command(bar,"Split last unit",()=>{
            groups[selected]--;
            groups.Insert(selected+1,1);
            Draw();
        },"\uE8A7");
        panel.Children.Add(bar);
        detail.Margin=new Thickness(3,16,0,6);
        panel.Children.Add(detail);
        panel.Children.Add(message);
        var body=new StackPanel();
        body.Children.Add(Card(panel));
        var note=DialogUI.Txt("Expanded packs still need N64 testing. The 128 KiB estimate is experimental.","Muted",13);
        note.Margin=new Thickness(19,12,16,10);
        body.Children.Add(note);
        Root.Children.Add(new ScrollViewer {Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        Draw();
    }
    void Draw()
    {
        diagram.Children.Clear();
        int start=0;
        for(int i=0;i<=groups.Count;i++) {
            int index=i;
            bool fixedPack=i==groups.Count;
            int width=fixedPack?1:groups[i];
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
        int first=groups.Take(selected).Sum(), units=groups[selected];
        detail.Text="P0"+(selected+1)+"    /    "+(units==1?"Unit "+(first+1):"Units "+(first+1)+"–"+(first+units))+
            "    /    "+Desk.CheckGroup(folder,first,units);
        Split.IsEnabled=units>1;
        string reason="";
        if(selected+1==groups.Count) reason="P09 cannot be merged.";
        else if(units+groups[selected+1]>4) reason="A preview pack can contain up to four units.";
        else {
            try { Desk.CheckGroup(folder,first,units+groups[selected+1]); }
            catch(InvalidDataException ex) { reason=ex.Message; }
        }
        Merge.IsEnabled=reason=="";
        message.Text=Merge.IsEnabled?"Merge with the next pack or select another pack.":"Merge unavailable. "+reason;
        message.SetResourceReference(TextBlock.ForegroundProperty,Merge.IsEnabled?"Muted":"Warn");
    }
}
