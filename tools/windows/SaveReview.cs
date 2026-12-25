using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Forms=System.Windows.Forms;
using Edge=System.Windows.Controls.Dock;

internal sealed class SaveConfirmation : Forms.Form
{
    internal readonly DockPanel Root;
    internal readonly StackPanel Folders=new StackPanel();

    internal SaveConfirmation(Desk desk,int count,Project project,string dirs)
    {
        Text="CPAK2040   /   Save complete";
        var paths=dirs.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        MinimumSize=new System.Drawing.Size(460,270);
        Root=DialogUI.Host(desk,this,540,196+Math.Min(paths.Length,4)*54);
        var header=new StackPanel();
        header.Children.Add(DialogUI.Txt("Saved and verified","Good",18,true));
        var summary=DialogUI.Txt(count+(count==1?" file":" files")+" saved locally. No changes to the Pico.","Ink");
        summary.Margin=new Thickness(0,4,0,0);
        header.Children.Add(summary);
        if(project!=null) {
            var revision=DialogUI.Txt("Revision "+System.Text.Encoding.ASCII.GetString(project.Head,0,8)+"    /    "+project.Name,"Muted",13);
            revision.TextWrapping=TextWrapping.NoWrap;
            revision.TextTrimming=TextTrimming.CharacterEllipsis;
            revision.ToolTip=project.Name;
            header.Children.Add(revision);
        }
        DialogUI.AddTo(Root,DialogUI.Box(header,false));
        var footer=DialogUI.Bar();
        footer.HorizontalAlignment=HorizontalAlignment.Right;
        var done=DialogUI.Command(footer,"Done",()=>DialogResult=Forms.DialogResult.OK,"",true,"Primary");
        done.IsDefault=true;
        done.IsCancel=true;
        Shown+=delegate {done.Focus();};
        DialogUI.AddTo(Root,DialogUI.Box(footer,false),Edge.Bottom);
        var title=DialogUI.Txt("RECOVERY COPIES","Muted",12,true);
        title.Margin=new Thickness(16,10,16,4);
        DialogUI.AddTo(Root,title);
        foreach(string folder in paths) {
            string path=folder;
            string source=Directory.GetParent(path).Parent.FullName;
            string label=source;
            if(project!=null) {
                if(String.Equals(source,project.Folder,StringComparison.OrdinalIgnoreCase)) label="Project files";
                if(String.Equals(source,Path.GetDirectoryName(project.HeadPath),StringComparison.OrdinalIgnoreCase)) label="Project metadata";
            }
            var row=new DockPanel {Margin=new Thickness(16,3,16,3),ToolTip=path};
            var actions=DialogUI.Bar();
            var name=DialogUI.Txt(label);
            name.TextWrapping=TextWrapping.NoWrap;
            name.TextTrimming=TextTrimming.CharacterEllipsis;
            var details=new StackPanel {VerticalAlignment=VerticalAlignment.Center};
            details.Children.Add(name);
            var error=DialogUI.Txt("Could not open this folder.","Warn",12);
            error.Visibility=Visibility.Collapsed;
            details.Children.Add(error);
            DialogUI.Command(actions,"Open folder",()=>{
                try {
                    if(!Directory.Exists(path)) throw new DirectoryNotFoundException();
                    System.Diagnostics.Process.Start("explorer.exe","\""+path+"\"");
                    error.Visibility=Visibility.Collapsed;
                } catch(Exception) { error.Visibility=Visibility.Visible; }
            },"\uE8DA");
            DialogUI.AddTo(row,actions,Edge.Right);
            row.Children.Add(details);
            Folders.Children.Add(row);
        }
        Root.Children.Add(new ScrollViewer {Content=Folders,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
    }
}

internal sealed class SaveReview : Forms.Form
{
    internal readonly DockPanel Root;
    internal readonly ListBox Files=new ListBox();
    internal readonly TextBox Revision=new TextBox {MaxLength=240,Padding=new Thickness(9,7,9,7)};
    internal PackFile Target {get; private set;}
    internal string Message {get {return Revision.Text.Trim();}}

    internal SaveReview(Desk desk,PackFile[] files,Func<PackFile,bool> inProject,Func<PackFile,string> describe)
    {
        Text="CPAK2040   /   Review pending changes";
        MinimumSize=new System.Drawing.Size(690,410);
        Root=DialogUI.Host(desk,this,900,Math.Min(620,395+files.Length*43));
        int count=files.Count(inProject);
        var header=new DockPanel();
        string total=files.Length+(files.Length==1?" pending file":" pending files");
        DialogUI.AddTo(header,DialogUI.Txt(total,"Blue",14,true),Edge.Right);
        header.Children.Add(DialogUI.Txt("Review pending changes","Ink",17,true));
        DialogUI.AddTo(Root,DialogUI.Box(header,false));

        var footer=new DockPanel();
        var actions=DialogUI.Bar();
        DialogUI.Command(actions,"Cancel",()=>DialogResult=Forms.DialogResult.Cancel).IsCancel=true;
        DialogUI.Command(actions,"Save all",()=>DialogResult=Forms.DialogResult.OK,"\uE74E",true,"Primary");
        DialogUI.AddTo(footer,actions,Edge.Right);
        footer.Children.Add(DialogUI.Txt("Saves all listed files locally. The Pico stays unchanged.","Muted",13));
        DialogUI.AddTo(Root,DialogUI.Box(footer,false),Edge.Bottom);
        if(count>0) {
            var area=new StackPanel {Margin=new Thickness(16,0,16,15)};
            area.Children.Add(DialogUI.Txt("REVISION MESSAGE     /     Optional for project edits","Muted",12,true));
            Revision.SetResourceReference(Control.BackgroundProperty,"Raised");
            Revision.SetResourceReference(Control.ForegroundProperty,"Ink");
            Revision.SetResourceReference(Control.BorderBrushProperty,"Line");
            Revision.SetResourceReference(TextBox.CaretBrushProperty,"Ink");
            Revision.Margin=new Thickness(0,7,0,0);
            System.Windows.Automation.AutomationProperties.SetName(Revision,"Optional revision message");
            area.Children.Add(Revision);
            DialogUI.AddTo(Root,area,Edge.Bottom);
        }
        var body=new DockPanel();
        var hint=DialogUI.Txt("Double-click a file to return to it without saving.","Muted",13);
        hint.Margin=new Thickness(0,0,0,10);
        DialogUI.AddTo(body,hint);
        var headings=Row("File","Pending edits","Location",true);
        var band=new Border {Child=headings,Padding=new Thickness(12,8,12,8)};
        band.SetResourceReference(Border.BackgroundProperty,"Raised");
        DialogUI.AddTo(body,band);
        foreach(var file in files) {
            var summary=describe(file);
            var location=inProject(file)?"Project   /   "+desk.Backup.Project.Name:Path.GetDirectoryName(file.PathName);
            var item=new ListBoxItem {Content=Row(Path.GetFileName(file.PathName),summary,location,false),
                Tag=file,ToolTip=file.PathName+"\n"+summary};
            item.MouseDoubleClick+=(sender,e)=>{
                if(e.ChangedButton==MouseButton.Left) { e.Handled=true; ReturnTo(file); }
            };
            Files.Items.Add(item);
        }
        Files.PreviewKeyDown+=(sender,e)=>{
            var item=Files.SelectedItem as ListBoxItem;
            if(item!=null && e.Key==Key.Enter) { e.Handled=true; ReturnTo((PackFile)item.Tag); }
        };
        Root.PreviewKeyDown+=(sender,e)=>{
            if(e.Key==Key.Escape) { e.Handled=true; DialogResult=Forms.DialogResult.Cancel; }
        };
        body.Children.Add(Files);
        var panel=DialogUI.Box(body);
        panel.Margin=new Thickness(16,14,16,14);
        Root.Children.Add(panel);
        Shown+=delegate { if(count>0) Revision.Focus(); else Files.Focus(); };
    }

    void ReturnTo(PackFile file)
    {
        Target=file;
        DialogResult=Forms.DialogResult.Retry;
    }

    static Grid Row(string file,string summary,string folder,bool heading)
    {
        var line=DialogUI.Columns(22,45,33);
        var name=DialogUI.Txt(file,heading?"Muted":"Ink",13,!heading);
        name.Margin=new Thickness(0,3,12,3);
        DialogUI.Cell(line,0,name);
        string tone=heading?"Muted":summary.StartsWith("- ")?"Danger":summary.StartsWith("+ ")?"Good":"Ink";
        var edits=DialogUI.Txt(summary,tone,13);
        edits.Margin=name.Margin;
        DialogUI.Cell(line,1,edits);
        DialogUI.Cell(line,2,DialogUI.Txt(folder,"Muted",13));
        return line;
    }
}
