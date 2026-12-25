using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;

internal sealed partial class Desk
{
    internal sealed partial class Studio
    {
        readonly TextBlock[] paths=new TextBlock[2], titles=new TextBlock[2], capacities=new TextBlock[2], hints=new TextBlock[2];
        readonly TextBlock[] units=new TextBlock[9];
        readonly Button[] cells=new Button[45], locks=new Button[2], formats=new Button[2], imports=new Button[2], exports=new Button[2];
        readonly ListBox[] lists={new ListBox(),new ListBox()};
        readonly ListBox files=new ListBox();
        readonly Grid[,] meters=new Grid[2,2];
        Button replace,copy,move,remove,export,controller,consolidate,layout;
        TextBlock noFiles;
        readonly System.Windows.Shapes.Rectangle[] dropFrames=new System.Windows.Shapes.Rectangle[2];
        bool updating;
        int active;
        int dragging=-1;
        Point origin;

        void BuildViews()
        {
            for(int i=0;i<2;i++) {
                int k=i;
                var path=Rows(Find<Grid>(k==0?"ProjectPath":"LocalPath"),0);
                var b=Command(path,"","\uE8E5",k==0?(Action)d.ChooseProject:d.PickLocal,k==0?"Open project":"Open local file or folder");
                b.HorizontalAlignment=HorizontalAlignment.Right;
                b.Padding=new Thickness(7,4,7,4);
                b.Margin=new Thickness(7,0,7,0);
                paths[k]=Label(path,"","Ink");
                paths[k].Margin=new Thickness(14,0,46,0);
                paths[k].TextTrimming=TextTrimming.CharacterEllipsis;
                paths[k].Cursor=Cursors.Hand;
                paths[k].MouseLeftButtonUp+=delegate { Execute(k==0?(Action)d.ChooseProject:d.PickLocal); };
                var pane=Rows(Find<Grid>(k==0?"Matrix":"Files"),41,0,45);
                var head=Row(pane,0);
                Label(head,k==0?"BANK MATRIX    /    45 units":"LOCAL MPK FILES","Ink",12).FontWeight=FontWeights.SemiBold;
                var body=Row(pane,1,false);
                var actions=Row(pane,2,false);
                var tools=Bar(actions,HorizontalAlignment.Left);
                locks[k]=Command(tools,"Lock","\uE72E",()=>d.ToggleLock(sides[k]));
                var right=Bar(actions);
                if(k==0) replace=Command(right,"Replace MPK…","\uE8AB",d.ReplacePack,"Stage a same-size local replacement");
                formats[k]=Command(right,"Format","\uE7BA",()=>d.Format(sides[k]));
                formats[k].SetResourceReference(Control.ForegroundProperty,"Danger");
                if(k==0) {
                    var legend=Bar(head);
                    Label(legend,"\u2014  Unformatted   ","Muted",11);
                    foreach(var entry in new[]{"Blue Selected","Violet P09","Warn Modified"}) {
                        var pair=entry.Split(' ');
                        Label(legend,"   ●  "+pair[1],pair[0],11);
                    }
                    BuildMatrix(body);
                    consolidate=Command(tools,"Consolidate","\uE8F1",d.ShowPlan);
                    layout=Command(tools,"Layout","\uE80A",d.ShowLayout,"Merge or split preview");
                    foreach(var item in new[]{locks[0],consolidate,layout,replace,formats[0]})
                        item.Padding=new Thickness(5,6,5,6);
                } else {
                    Command(Bar(head),"New MPK","\uE710",d.NewLocalDialog);
                    controller=Command(tools,"Controller 1  ▾","",null);
                    controller.Click+=delegate {
                        Menu(controller,Enumerable.Range(1,4).Select(x=>"Controller "+x).ToArray(),
                            Enumerable.Range(0,4).Select(x=>(Action)(()=>d.RightPane.Controller.SelectedIndex=x)).ToArray());
                    };
                    BuildTable(body,files,false);
                    noFiles=Label(body,"Open a folder or an MPK to browse local files.","Muted");
                    Grid.SetRow(noFiles,1);
                    noFiles.HorizontalAlignment=HorizontalAlignment.Center;
                    files.SelectionChanged+=delegate {
                        if(updating || files.SelectedItem==null) return;
                        var file=(PackFile)((ListBoxItem)files.SelectedItem).Tag;
                        Execute(()=>d.SelectLocal(file.PathName));
                    };
                }
                BuildInspector(k);
            }
            var bar=Find<StackPanel>("Transfer");
            copy=Command(bar,"Copy  →","\uE8C8",()=>Transfer(false));
            move=Command(bar,"Move  →","\uE8DE",()=>Transfer(true));
            export=Command(bar,"Export note","\uEDE1",delegate {
                var n=SelectedNotes().Single();
                Export(sides[active].File.Name+"-slot"+n.Slot+".cpnote",n.Encode());
            });
            remove=Command(bar,"Delete selected","\uE74D",()=>d.DeleteSelected(sides[active],SelectedNotes()));
            remove.SetResourceReference(Control.ForegroundProperty,"Danger");
        }

        void BuildMatrix(Grid grid)
        {
            grid.Margin=new Thickness(9,3,9,4);
            grid.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(35)});
            grid.RowDefinitions.Add(new RowDefinition {Height=new GridLength(21)});
            for(int i=1;i<=9;i++) {
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                var col=units[i-1]=Label(grid,"P0"+i,i==9?"Violet":"Muted",11);
                col.HorizontalAlignment=HorizontalAlignment.Center;
                Grid.SetColumn(col,i);
            }
            for(int f=1;f<=5;f++) {
                grid.RowDefinitions.Add(new RowDefinition());
                Grid.SetRow(Label(grid,"F0"+f,"Muted",11),f);
                for(int j=1;j<=9;j++) {
                    int index=(f-1)*9+j-1;
                    var cell=cells[index]=new Button {Margin=new Thickness(2,2,2,2),Padding=new Thickness(2,0,2,0),
                        VerticalAlignment=VerticalAlignment.Stretch,FontSize=12};
                    Grid.SetColumn(cell,j);
                    Grid.SetRow(cell,f);
                    grid.Children.Add(cell);
                    cell.Click+=delegate { Execute(()=>d.LeftPane.File=d.Backup.Files[index]); };
                    cell.AllowDrop=true;
                    cell.DragOver+=(s,e)=>DropEffect(0,e);
                    cell.Drop+=delegate(object sender,DragEventArgs e) {
                        if(dragging!=1) return;
                        Execute(delegate { d.LeftPane.File=d.Backup.Files[index]; Transfer(e.KeyStates.HasFlag(DragDropKeyStates.ShiftKey)); });
                    };
                }
            }
        }
        static Grid Meter(Grid parent,string color)
        {
            var grid=new Grid {Height=2,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(4,0,4,1)};
            grid.SetResourceReference(Panel.BackgroundProperty,"Line");
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            var indicator=new Border {CornerRadius=new CornerRadius(2)};
            indicator.SetResourceReference(Border.BackgroundProperty,color);
            grid.Children.Add(indicator);
            parent.Children.Add(grid);
            return grid;
        }
        static void SetMeter(Grid grid,int used,int total)
        {
            grid.ColumnDefinitions[0].Width=new GridLength(used,GridUnitType.Star);
            grid.ColumnDefinitions[1].Width=new GridLength(total-used,GridUnitType.Star);
        }
        void DrawCell(int i)
        {
            var cell=cells[i];
            var file=d.Backup==null?null:d.Backup.Files[i];
            cell.Visibility=file!=null && file.Inactive?Visibility.Collapsed:Visibility.Visible;
            if(file!=null && file.Inactive) { cell.Content=null; cell.IsEnabled=false; return; }
            int unit=file==null?i%9:d.Backup.Files.Skip(i/9*9).Take(i%9).Sum(f=>f.Width);
            Grid.SetColumn(cell,1+Math.Min(8,unit));
            Grid.SetColumnSpan(cell,file==null?1:Math.Max(1,Math.Min(4,file.Width)));
            bool selected=file!=null && file==d.LeftPane.File;
            bool compat=i%9==8;
            Background(cell,selected?"Selection":compat?"Purple":"Raised");
            cell.SetResourceReference(Control.BorderBrushProperty,selected?"Blue":compat?"Violet":"Line");
            cell.BorderThickness=new Thickness(selected?2:1);
            cell.IsEnabled=file!=null;
            var box=new Grid();
            cell.Content=box;
            OfflinePack pack=null;
            string status=file==null?"No project":file.Describe(0,out pack);
            bool warning=pack==null && file!=null && status!="Erased";
            string value=file==null?"—":warning?"Check":pack==null?"\u2014":pack.Notes.Count==16?"16/16":pack.Used+"/"+pack.Capacity;
            if(file!=null && d.Backup.Expanded && !compat) {
                value="P0"+(i%9+1)+(file.Width>1?" · "+file.Width*32+" KiB":"")+"\n"+value;
            }
            var label=Label(box,value,warning?"Warn":selected?"Blue":compat?"Violet":"Ink",11.5);
            label.HorizontalAlignment=HorizontalAlignment.Center;
            label.TextAlignment=TextAlignment.Center;
            if(file!=null && d.Backup.Expanded && !compat) {
                label.FontSize=10;
                label.LineHeight=11;
            }
            label.Margin=new Thickness(0,0,0,pack==null?0:3);
            if(pack!=null) SetMeter(Meter(box,compat?"Violet":"Blue"),pack.Used,pack.Capacity);
            if(file!=null && file.Locked) {
                var icon=Label(box,"\uE72E","Muted",10);
                icon.FontFamily=new FontFamily("Segoe MDL2 Assets");
                icon.VerticalAlignment=VerticalAlignment.Top;
            }
            if(file!=null && file.Changed) {
                var icon=Label(box,"●","Warn",10);
                icon.HorizontalAlignment=HorizontalAlignment.Right;
                icon.VerticalAlignment=VerticalAlignment.Top;
            }
            string info=PakFiles.Name(i)+(file!=null?"    /    Units "+(unit+1)+"–"+(unit+file.Width):"")+(compat?"   /   Compatibility":"")+"\n"+
                (status=="Erased"?"Unformatted":status)+(pack==null?"":"    "+(pack.Capacity-pack.Used)+" pages free    "+(16-pack.Notes.Count)+" note slots free")+
                (file!=null && file.Locked?"    Locked":"")+(file!=null && file.Changed?"    Modified":"");
            cell.ToolTip=info;
            AutomationProperties.SetName(cell,info);
        }
        static Grid Columns(bool notes,params string[] text)
        {
            var grid=new Grid();
            var sizes=notes?new[]{38,0,133,50}:new[]{0,76,116};
            for(int i=0;i<text.Length;i++) {
                grid.ColumnDefinitions.Add(new ColumnDefinition {Width=sizes[i]==0?new GridLength(1,GridUnitType.Star):new GridLength(sizes[i])});
                Grid.SetColumn(Label(grid,text[i],notes && i==2?"Muted":"Ink"),i);
            }
            return grid;
        }
        static void BuildTable(Grid body,ListBox list,bool notes)
        {
            body.Margin=new Thickness(0);
            body.RowDefinitions.Add(new RowDefinition {Height=new GridLength(30)});
            body.RowDefinitions.Add(new RowDefinition());
            var head=Columns(notes,notes?new[]{"#","Note name","Game / company","Pages"}:new[]{"File name","Size","Status"});
            foreach(TextBlock text in head.Children) { Tone(text,"Muted"); text.FontSize=12; }
            var band=new Border {Padding=new Thickness(12,0,12,0),Child=head};
            band.SetResourceReference(Border.BackgroundProperty,"Raised");
            body.Children.Add(band);
            Grid.SetRow(list,1);
            body.Children.Add(list);
        }

        void BuildInspector(int k)
        {
            var side=sides[k];
            var pane=Rows(Find<Grid>(k==0?"Left":"Right"),41,32,0);
            var top=Row(pane,0,false);
            var bar=Bar(top);
            titles[k]=Label(top,"","Ink",12);
            titles[k].FontWeight=FontWeights.SemiBold;
            titles[k].Margin=new Thickness(0,0,262,0);
            imports[k]=Command(bar,"Import note","\uE896",()=>d.ImportNote(side));
            exports[k]=Command(bar,"Export MPK","\uEDE1",delegate {
                Export(side.File.Name+(side.File.Count==4?"-P"+(side.Index+1):"")+".mpk",side.File.Slice(side.Index));
            });
            var usage=Row(pane,1,false);
            capacities[k]=Label(usage,"","Muted",12);
            capacities[k].VerticalAlignment=VerticalAlignment.Top;
            for(int i=0;i<2;i++) {
                var m=meters[k,i]=Meter(usage,i==0?"Blue":"Violet");
                m.Margin=new Thickness(i==0?0:148,0,0,7);
                m.Width=i==0?133:116;
                m.HorizontalAlignment=HorizontalAlignment.Left;
            }
            var body=Row(pane,2,false);
            var list=lists[k];
            list.SelectionMode=SelectionMode.Extended;
            BuildTable(body,list,true);
            var frame=dropFrames[k]=new System.Windows.Shapes.Rectangle {StrokeThickness=1.5,StrokeDashArray=new DoubleCollection{4,3},
                Margin=new Thickness(14,10,14,10),RadiusX=6,RadiusY=6,IsHitTestVisible=false};
            frame.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"Line");
            Grid.SetRow(frame,1);
            body.Children.Add(frame);
            hints[k]=Label(body,"","Muted");
            hints[k].HorizontalAlignment=HorizontalAlignment.Center;
            hints[k].TextAlignment=TextAlignment.Center;
            hints[k].IsHitTestVisible=false;
            Grid.SetRow(hints[k],1);
            list.SelectionChanged+=delegate {
                if(updating) return;
                if(list.SelectedItems.Count>0) {
                    active=k;
                    lists[1-k].UnselectAll();
                }
                UpdateActions();
            };
            list.MouseDoubleClick+=delegate {
                if(list.SelectedItem!=null) d.NoteDetails((PakNote)((ListBoxItem)list.SelectedItem).Tag);
            };
            list.KeyDown+=(s,e)=>{
                if(e.Key==Key.Delete && active==k && remove.IsEnabled) {
                    e.Handled=true;
                    Execute(()=>d.DeleteSelected(side,SelectedNotes()));
                }
            };
            list.PreviewMouseLeftButtonDown+=(s,e)=>origin=e.GetPosition(list);
            list.MouseMove+=(s,e)=>{
                if(e.LeftButton!=MouseButtonState.Pressed || active!=k || list.SelectedItems.Count==0 ||
                   dragging!=-1 || (e.GetPosition(list)-origin).Length<6) return;
                dragging=k;
                try { System.Windows.DragDrop.DoDragDrop(list,new DataObject("CPAK-note","internal"),DragDropEffects.Copy|DragDropEffects.Move); }
                finally { dragging=-1; }
            };
            body.AllowDrop=true;
            body.PreviewDragOver+=(s,e)=>DropEffect(k,e);
            body.PreviewDrop+=(s,e)=>{
                if(dragging==1-k) Execute(()=>Transfer(e.KeyStates.HasFlag(DragDropKeyStates.ShiftKey)));
                e.Handled=true;
            };
        }
        void DropEffect(int target,DragEventArgs e)
        {
            e.Effects=dragging!=1-target?DragDropEffects.None:e.KeyStates.HasFlag(DragDropKeyStates.ShiftKey)?DragDropEffects.Move:DragDropEffects.Copy;
            e.Handled=true;
        }
        PakNote[] SelectedNotes()
        {
            return lists[active].SelectedItems.Cast<ListBoxItem>().Select(x=>(PakNote)x.Tag).OrderBy(x=>x.Slot).ToArray();
        }
        void Transfer(bool moving)
        {
            var notes=SelectedNotes();
            if(notes.Length!=0) d.TransferNotes(sides[active],sides[1-active],notes,moving);
        }
        bool Editable(int k)
        {
            var file=sides[k].File;
            return file!=null && !file.Locked && file.Problem==null &&
                (k==0?d.Backup.Trusted && !Project.InHistory(d.Backup.Folder):!Managed(d.directory));
        }
        static void Caption(Button b,string text)
        {
            var panel=(StackPanel)b.Content;
            ((TextBlock)panel.Children[panel.Children.Count-1]).Text=text;
            AutomationProperties.SetName(b,text);
            b.ToolTip=text;
        }
        void UpdateActions()
        {
            int n=lists[active].SelectedItems.Count;
            Caption(copy,active==0?"Copy  →":"←  Copy");
            Caption(move,active==0?"Move  →":"←  Move");
            copy.IsEnabled=n>0 && imports[1-active].IsEnabled;
            remove.IsEnabled=n>0 && Editable(active);
            move.IsEnabled=copy.IsEnabled && remove.IsEnabled;
            export.IsEnabled=n==1;
        }
        void Inspect(int k)
        {
            var side=sides[k];
            var file=side.File;
            OfflinePack pack=null;
            string state=file==null?"":file.Describe(side.Index,out pack);
            if(state=="Erased") state="Unformatted";
            titles[k].Text=file==null?"INSPECTOR":file.Name+"    /    "+(file.Count==4?"P"+(side.Index+1)+"    /    ":"")+
                (file.Locked?"Locked    ":"")+(pack==null && state!="Unformatted"?"Check":state);
            titles[k].ToolTip=file==null?null:file.PathName+"\n"+state;
            locks[k].IsEnabled=file!=null && (k!=0 || d.Backup.Trusted);
            Caption(locks[k],file!=null && file.Locked?"Unlock":"Lock");
            formats[k].IsEnabled=Editable(k);
            if(k==0) replace.IsEnabled=formats[k].IsEnabled && d.Backup!=null && d.Backup.Project!=null;
            exports[k].IsEnabled=file!=null && file.Problem==null;
            imports[k].IsEnabled=formats[k].IsEnabled && (pack!=null || state=="Unformatted");
            capacities[k].Text=pack==null?(file==null?"Select a pack above":state):
                pack.Used+" / "+pack.Capacity+" pages                   "+pack.Notes.Count+" / 16 notes                "+(pack.Capacity-pack.Used)+" pages free";
            capacities[k].ToolTip=capacities[k].Text;
            for(int j=0;j<2;j++) meters[k,j].Visibility=pack==null?Visibility.Collapsed:Visibility.Visible;
            var list=lists[k];
            var selected=list.SelectedItems.Cast<ListBoxItem>().Select(x=>x.Tag).ToArray();
            list.Items.Clear();
            if(pack!=null) {
                SetMeter(meters[k,0],pack.Used,pack.Capacity);
                SetMeter(meters[k,1],pack.Notes.Count,16);
                foreach(var note in pack.Notes) {
                    var item=new ListBoxItem {Tag=note,Content=Columns(true,note.Slot.ToString("00"),note.Title,note.Game,note.Pages.ToString())};
                    list.Items.Add(item);
                    item.IsSelected=selected.Contains(note);
                }
            }
            hints[k].Text=file==null?(k==0?"Open a project to inspect its notes":"Choose a local file"):
                state=="Unformatted"?"Unformatted pack\nDrop notes here to format and transfer":
                pack==null?"Back up this image before formatting":
                !Editable(k)?"No notes in this pack":"Drop notes here or choose Import note";
            hints[k].Visibility=list.Items.Count==0?Visibility.Visible:Visibility.Collapsed;
            dropFrames[k].Visibility=hints[k].Visibility;
        }
        static string CompactPath(string path)
        {
            if(path.Length<50) return path;
            string end=path.TrimEnd('\\');
            string dir=Path.GetDirectoryName(end);
            if(Path.GetFileName(dir).Length>24) return Path.GetPathRoot(path)+"\u2026\\"+Path.GetFileName(end);
            return Path.GetPathRoot(path)+"\u2026\\"+Path.GetFileName(dir)+"\\"+Path.GetFileName(end);
        }
        static ScrollViewer Viewer(DependencyObject node)
        {
            if(node is ScrollViewer) return (ScrollViewer)node;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++) {
                var viewer=Viewer(VisualTreeHelper.GetChild(node,i));
                if(viewer!=null) return viewer;
            }
            return null;
        }
        void UpdateViews()
        {
            updating=true;
            try {
                var project=d.Backup;
                paths[0].Text=project==null?"PROJECT     Choose a project or verified backup":
                    "PROJECT     "+(project.Project==null?"Backup":project.Project.Name)+"     /     "+CompactPath(project.Folder);
                paths[1].Text=d.directory==null?"LOCAL FILES     Open a folder or MPK":"LOCAL FILES     "+CompactPath(d.directory);
                paths[0].ToolTip=project==null?"Open project":project.Folder;
                paths[1].ToolTip=d.directory??"Open local";
                for(int i=0;i<8;i++) units[i].Text=(project!=null && project.Expanded?"U0":"P0")+(i+1);
                for(int i=0;i<45;i++) DrawCell(i);
                layout.IsEnabled=project!=null && project.Trusted;
                consolidate.IsEnabled=layout.IsEnabled && d.LeftPane.File!=null && !d.LeftPane.File.Locked &&
                    !d.LeftPane.File.Name.EndsWith("P09");
                bool reload=files.Items.Count!=d.browser.Items.Count;
                if(!reload) for(int i=0;i<files.Items.Count;i++) {
                    if(((ListBoxItem)files.Items[i]).Tag!=d.browser.Items[i].Tag) { reload=true; break; }
                }
                if(reload) files.Items.Clear();
                int selected=-1;
                for(int i=0;i<d.browser.Items.Count;i++) {
                    var row=d.browser.Items[i];
                    var file=(PackFile)row.Tag;
                    string status=row.SubItems[2].Text;
                    var item=reload?new ListBoxItem {Tag=file}:(ListBoxItem)files.Items[i];
                    string tip=file.PathName+"\n"+status+"\n"+row.Text;
                    if(reload || !Object.Equals(tip,item.ToolTip)) {
                        item.ToolTip=tip;
                        item.Content=Columns(false,row.Text,row.SubItems[1].Text,status=="Erased"?"Unformatted":status);
                        AutomationProperties.SetName(item,row.Text+" "+status);
                    }
                    if(reload) files.Items.Add(item);
                    if(file==d.RightPane.File) selected=i;
                }
                if(files.SelectedIndex!=selected) {
                    files.SelectedIndex=selected;
                    if(selected>=0) {
                        files.UpdateLayout();
                        files.ScrollIntoView(files.SelectedItem);
                        var viewer=Viewer(files);
                        if(viewer!=null && selected==files.Items.Count-1) viewer.ScrollToBottom();
                    }
                }
                noFiles.Visibility=files.Items.Count==0?Visibility.Visible:Visibility.Collapsed;
                controller.Visibility=d.RightPane.File!=null && d.RightPane.File.Count==4?Visibility.Visible:Visibility.Collapsed;
                Caption(controller,"Controller "+(d.RightPane.Index+1)+"  ▾");
                Inspect(0);
                Inspect(1);
                UpdateActions();
            } finally { updating=false; }
        }
    }
}
