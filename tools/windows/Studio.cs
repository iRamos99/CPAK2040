using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Markup;
using Forms=System.Windows.Forms;

internal sealed partial class Desk
{
    internal ResourceDictionary DeviceTheme;
    internal Studio StartStudio()
    {
        Text="CPAK2040    /    Pack Manager    4.9.1 dev";
        // Keep the original form as owner for native dialogs, close guards and journal recovery.
        Controls[0].Visible=false;
        GC.KeepAlive(browser.Handle);
        Padding=Forms.Padding.Empty;
        var view=new Studio(this);
        DeviceTheme=view.Root.Resources;
        // Measure against the available client area, never the scaled content size.
        var viewport=new Grid();
        viewport.Children.Add(view.Root);
        viewport.SizeChanged+=delegate {
            double scale=Math.Min(1,Math.Min(viewport.ActualWidth/1010,viewport.ActualHeight/610));
            if(scale>0) view.Root.LayoutTransform=scale==1?Transform.Identity:new ScaleTransform(scale,scale);
        };
        var host=new System.Windows.Forms.Integration.ElementHost { Dock=Forms.DockStyle.Fill,Child=viewport };
        Controls.Add(host);
        host.BringToFront();
        MinimumSize=new System.Drawing.Size(1010,650);
        Size=new System.Drawing.Size(1420,900);
        Shown+=delegate {
            var area=Forms.Screen.FromControl(this).WorkingArea;
            if(Width>area.Width || Height>area.Height) WindowState=Forms.FormWindowState.Maximized;
            view.WatchDevice();
        };
        return view;
    }

    internal sealed partial class Studio
    {
        readonly Desk d;
        internal readonly Grid Root;
        readonly Side[] sides;
        readonly TextBlock revision,summary,pending,deviceLabel;
        readonly Button save,undoAction,history,discard,push;
        bool light;
        string mode="Offline";
        readonly Forms.Timer timer=new Forms.Timer { Interval=3000 };
        readonly string settings=Path.Combine(Journal.Folder,"appearance.txt");

        internal Studio(Desk desk)
        {
            d=desk;
            sides=new[]{d.LeftPane,d.RightPane};
            using(var stream=typeof(Desk).Assembly.GetManifestResourceStream("Studio.xaml"))
                Root=(Grid)XamlReader.Load(stream);
            try { light=File.Exists(settings) && File.ReadAllText(settings)=="light"; }
            catch(IOException) {} catch(UnauthorizedAccessException) {}
            Palette();
            var start=Find<StackPanel>("Start");
            var edit=Find<StackPanel>("Edit");
            var end=Find<StackPanel>("End");
            var device=Command(start,"Device offline","\uE88E",null);
            deviceLabel=(TextBlock)((StackPanel)device.Content).Children[1];
            device.Click+=delegate {
                deviceMenu=BuildDeviceMenu(device);
                deviceMenu.IsOpen=true;
            };
            Command(start,"Open project","\uE8E5",d.ChooseProject);
            var projects=Command(start,"","\uE70D",null,"Project options");
            projects.Click+=delegate { Menu(projects,new[]{"New project...","Clone saved project...","Format all unformatted packs...","History..."},new Action[]{
                ()=>d.CreateProject(null),d.cloneButton.Enabled?(Action)delegate {
                    if(d.ResolvePending()) d.CreateProject(new Collection45(d.Backup.Folder));
                }:null,history.IsEnabled?(Action)(()=>d.FormatUnformatted(Confirm)):null,
                history.IsEnabled?(Action)d.HistoryWindow:null}); };
            undoAction=Command(edit,"Undo","\uE7A7",d.Undo,"Undo   Ctrl+Z");
            history=Command(edit,"History","\uE81C",d.HistoryWindow);
            discard=Command(edit,"Discard","\uE72C",delegate { if(Confirm("Discard all unsaved changes across all folders?")) d.DiscardAll(); });
            Command(end,"","\uE793",delegate {
                light=!light;
                Palette();
                Directory.CreateDirectory(Journal.Folder);
                File.WriteAllText(settings,light?"light":"dark");
            },"Switch light or dark theme");
            save=Command(end,"Save","\uE74E",d.SavePending,"Review changes   Ctrl+S");
            Primary(save);
            push=Command(end,"Push to device","\uE898",()=>d.OpenMaintenance(false,true),"Review a push before writing");
            var footer=Find<Grid>("Footer");
            revision=Label(footer,"","Muted",12);
            summary=Label(footer,"","Muted",12);
            summary.HorizontalAlignment=HorizontalAlignment.Center;
            pending=Label(footer,"","Muted",12);
            pending.HorizontalAlignment=HorizontalAlignment.Right;
            BuildViews();
            Root.PreviewKeyDown+=(sender,e)=>{
                if(Keyboard.Modifiers!=System.Windows.Input.ModifierKeys.Control || (e.Key!=Key.S && e.Key!=Key.Z)) return;
                e.Handled=true;
                Execute(e.Key==Key.S?(Action)d.SavePending:d.Undo);
            };
            Refresh();
            d.Disposed+=delegate { timer.Dispose(); };
        }
        internal void WatchDevice()
        {
            timer.Tick+=delegate { if(d.Enabled) Scan(); };
            timer.Start();
            Scan();
        }
        bool scanning,ejecting;
        System.Threading.Tasks.Task<string> scanTask;
        async void Scan()
        {
            if(scanning || ejecting) return;
            scanning=true;
            try {
                scanTask=System.Threading.Tasks.Task.Run((Func<string>)DetectMode);
                mode=await scanTask;

            } catch(IOException) { mode="Offline"; }
            catch(UnauthorizedAccessException) { mode="Offline"; }
            finally { scanning=false; if(!d.IsDisposed) DeviceState(); }
        }
        static string DetectMode()
        {
            string found="Offline";
            foreach(var drive in DriveInfo.GetDrives()) {
                try {
                    if(drive.DriveType!=DriveType.Removable || !drive.IsReady) continue;
                    string label=drive.VolumeLabel;
                    string detected;
                    if(label==PakFiles.UnifiedLabel) { PakFiles.CheckMaintenance(drive.Name); detected="Unified USB"; }
                    else if(label=="CPAK44READ") { PakFiles.CheckMaintenance(drive.Name); detected="Maintenance"; }
                    else if(label==PakFiles.Label) detected=PakFiles.Identify(drive.Name)==PakFiles.Backup?"Backup":"Restore";
                    else continue;
                    if(found!="Offline") return "Multiple";
                    found=detected;
                } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(InvalidDataException) {}
            }
            return found;
        }
        ContextMenu deviceMenu;
        ContextMenu BuildDeviceMenu(Button anchor)
        {
            bool maintenance=mode=="Maintenance";
            bool legacy=mode=="Backup" || mode=="Restore";
            Action backup=null;
            if(maintenance) backup=()=>d.OpenMaintenance(true);
            else if(legacy) backup=d.LegacyDevice;
            var menu=new ContextMenu {Tag=mode,PlacementTarget=anchor,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
            if(mode=="Unified USB") {
                AddMenuItem(menu,"Manage device...",d.Backup!=null && d.Backup.Expanded?null:(Action)d.Maintenance);
            } else {
                AddMenuItem(menu,"Maintenance...",maintenance?(Action)d.Maintenance:null);
                AddMenuItem(menu,maintenance?"Project backup / restore...":"Backup / single restore...",backup);
            }
            if(mode=="Unified USB") AddMenuItem(menu,"Resume new Pico setup...",()=>d.SetupNewPico(true));
            else AddMenuItem(menu,"Set up a new Pico...",mode=="Offline"?(Action)(()=>d.SetupNewPico(false)):null);
            AddMenuItem(menu,"Navigation & LED guide",()=>{using(var guide=new PicoGuide(d)) guide.ShowDialog(d);});
            menu.Items.Add(new Separator());
            AddMenuItem(menu,"Safely eject Pico",CanEject()?(Action)EjectPico:null);
            return menu;
        }
        // Device operations (including automatic reconnect) own a modal dialog.
        // The main window must be available before starting another operation.
        bool CanEject() { return mode=="Unified USB" && !ejecting && d.Enabled && d.OwnedForms.Length==0; }
        void EjectPico()
        {
            if(!CanEject()) return;
            ejecting=true;
            Exception failure=null;
            try {
                using(var progress=new Forms.Form { Text="Safely eject Pico",ControlBox=false,
                    FormBorderStyle=Forms.FormBorderStyle.FixedDialog,ShowInTaskbar=false,
                    StartPosition=Forms.FormStartPosition.CenterParent,Width=400,Height=120 }) {
                    progress.Controls.Add(new Forms.Label { Dock=Forms.DockStyle.Fill,
                        TextAlign=System.Drawing.ContentAlignment.MiddleCenter,
                        Text="Checking the Pico and requesting safe removal…\r\nKeep the USB cable connected." });
                    bool finished=false;
                    progress.FormClosing+=delegate(object sender,Forms.FormClosingEventArgs e) { e.Cancel=!finished; };
                    progress.Shown+=async delegate {
                        try {
                            if(scanning) await scanTask;
                            await System.Threading.Tasks.Task.Run((Action)Unified.Eject);
                        } catch(Exception ex) { failure=ex; }
                        finally { finished=true; progress.Close(); }
                    };
                    progress.ShowDialog(d);
                    if(!finished) throw new IOException("Ejection was not confirmed. Keep the Pico connected.");
                }
                var refusal=failure as Unified.EjectFailure;
                if(refusal!=null) {
                    using(var dialog=EjectWarning(refusal)) dialog.ShowDialog(d);
                    return;
                }
                if(failure!=null) throw new IOException(failure.Message,failure);
                mode="Offline";
                DeviceState();
                Forms.MessageBox.Show(d,"Pico safely ejected. You may now disconnect it.","Pack Manager",
                    Forms.MessageBoxButtons.OK,Forms.MessageBoxIcon.Information);
            } finally { ejecting=false; Scan(); }
        }
        static Forms.Form EjectWarning(Unified.EjectFailure error)
        {
            var dialog=new Forms.Form { Text="Pico still connected",StartPosition=Forms.FormStartPosition.CenterParent,
                FormBorderStyle=Forms.FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false,
                ShowInTaskbar=false,AutoSize=true,AutoSizeMode=Forms.AutoSizeMode.GrowAndShrink,Padding=new Forms.Padding(12) };
            var panel=new Forms.FlowLayoutPanel {AutoSize=true,FlowDirection=Forms.FlowDirection.TopDown,WrapContents=false};
            var details=new Forms.TextBox {Multiline=true,ReadOnly=true,Width=400,Height=96,
                ScrollBars=Forms.ScrollBars.Vertical,Visible=false,Text=error.Details};
            var toggle=new Forms.Button {Text="Show details",AutoSize=true};
            toggle.Click+=delegate {
                details.Visible=!details.Visible;
                toggle.Text=details.Visible?"Hide details":"Show details";
            };
            var ok=new Forms.Button {Text="OK",DialogResult=Forms.DialogResult.OK,Anchor=Forms.AnchorStyles.Right};
            panel.Controls.AddRange(new Forms.Control[] {new Forms.Label {Text=error.Message,AutoSize=true,
                MaximumSize=new System.Drawing.Size(400,0)},toggle,details,ok});
            dialog.Controls.Add(panel);
            dialog.AcceptButton=dialog.CancelButton=ok;
            return dialog;
        }
        void DeviceState()
        {
            if(deviceMenu!=null && deviceMenu.IsOpen && !Equals(deviceMenu.Tag,mode)) deviceMenu.IsOpen=false;
            deviceLabel.Text="Device   "+(mode=="Offline"?"Offline":mode=="Multiple"?"Multiple":"Connected")+"  \u2304";
            Tone(deviceLabel,mode=="Offline"?"Muted":mode=="Multiple"?"Warn":"Good");
            push.ToolTip=d.Backup!=null && d.Backup.Expanded?"Expanded layouts are offline only":"Review a push before writing";
            push.IsEnabled=(mode=="Unified USB" || mode=="Maintenance") && d.historyButton.Enabled && !d.Backup.Expanded && d.PendingCount==0;
        }
        void Palette()
        {
            string[] keys={"Canvas","Surface","Raised","Line","Rule","Ink","Muted","Blue","Selection","Purple","Violet","Good","Warn","Danger","Primary"};
            string[] values=(light?
                "F1F4F8 FFFFFF F5F7FA CBD4E0 E0E6ED 162339 51637B 126AD0 DEEDFF F1EBFF 7440B0 087553 A04E00 BA2C37 1566CF":
                "0D1117 131A22 1D2631 33404F 25303D EDF3FB A1B2C6 65AEFF 203953 2C2343 C5A1FF 5FD5AD F2B658 FF8986 236DCC").Split(' ');
            for(int i=0;i<keys.Length;i++) Root.Resources[keys[i]]=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+values[i]));
        }
        T Find<T>(string name) where T:class { return (T)Root.FindName(name); }
        static void Tone(FrameworkElement e,string key) { e.SetResourceReference(TextBlock.ForegroundProperty,key); }
        static void Background(Control c,string key) { c.SetResourceReference(Control.BackgroundProperty,key); }
        static TextBlock Label(Panel panel,string text,string key="Ink",double size=13)
        {
            var t=new TextBlock {Text=text,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=size};
            Tone(t,key);
            if(panel!=null) panel.Children.Add(t);
            return t;
        }
        static void Primary(Button button)
        {
            Background(button,"Primary");
            button.Foreground=Brushes.White;
            button.SetResourceReference(Control.BorderBrushProperty,"Primary");
        }
        void Execute(Action action)
        {
            d.Run(action);
            d.RefreshAll();
            Refresh();
        }
        Button Command(Panel panel,string text,string glyph,Action action,string tip=null)
        {
            var content=new StackPanel {Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
            if(glyph!="") content.Children.Add(new TextBlock {Text=glyph,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=13,
                VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,text==""?0:7,0)});
            if(text!="") content.Children.Add(new TextBlock {Text=text,VerticalAlignment=VerticalAlignment.Center});
            var b=new Button {Content=content,ToolTip=tip??text};
            AutomationProperties.SetName(b,tip??text);
            if(action!=null) b.Click+=delegate { Execute(action); };
            panel.Children.Add(b);
            return b;
        }
        void Menu(Button anchor,string[] titles,Action[] actions)
        {
            var menu=new ContextMenu {PlacementTarget=anchor,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
            for(int i=0;i<titles.Length;i++) AddMenuItem(menu,titles[i],actions[i]);
            menu.IsOpen=true;
        }
        void AddMenuItem(ContextMenu menu,string title,Action action)
        {
            var item=new MenuItem {Header=title,IsEnabled=action!=null};
            item.Click+=delegate { if(action!=null) Execute(action); };
            menu.Items.Add(item);
        }
        static Grid Rows(Panel parent,params int[] heights)
        {
            var grid=new Grid();
            var frame=new Border {CornerRadius=new CornerRadius(8),BorderThickness=new Thickness(1),Margin=new Thickness(6),Child=grid};
            frame.SetResourceReference(Border.BackgroundProperty,"Surface");
            frame.SetResourceReference(Border.BorderBrushProperty,"Line");
            parent.Children.Add(frame);
            foreach(int h in heights) grid.RowDefinitions.Add(new RowDefinition {Height=h==0?new GridLength(1,GridUnitType.Star):new GridLength(h)});
            return grid;
        }
        static Grid Row(Grid parent,int index,bool line=true)
        {
            var grid=new Grid {Margin=new Thickness(12,0,12,0)};
            Grid.SetRow(grid,index);
            parent.Children.Add(grid);
            if(line) {
                var border=new Border {Height=1,VerticalAlignment=VerticalAlignment.Bottom};
                border.SetResourceReference(Border.BackgroundProperty,"Rule");
                Grid.SetRow(border,index);
                parent.Children.Add(border);
            }
            return grid;
        }
        static StackPanel Bar(Panel parent,HorizontalAlignment alignment=HorizontalAlignment.Right)
        {
            var bar=new StackPanel {Orientation=Orientation.Horizontal,HorizontalAlignment=alignment};
            parent.Children.Add(bar);
            return bar;
        }
        void Refresh()
        {
            var project=d.Backup==null?null:d.Backup.Project;
            revision.Text=project==null?"CPAK2040    /    4.9.1":"Revision   "+System.Text.Encoding.ASCII.GetString(project.Head,0,8);
            summary.MaxWidth=360;
            summary.Text=d.Backup==null?"No project open":!d.Backup.Trusted?"Recovery only    "+d.Backup.Error:
                (d.Backup.Expanded?"Offline only · "+d.Backup.Files.Count(f=>!f.Inactive)+" packs":"45 packs")+"     /     "+d.Backup.Files.Count(x=>x.Changed)+" modified";
            summary.ToolTip=summary.Text;
            int count=d.PendingCount;
            pending.Text=count==0?"No unsaved changes":count+" unsaved file"+(count==1?"":"s");
            Tone(pending,count>0?"Warn":"Muted");
            save.IsEnabled=count>0;
            undoAction.IsEnabled=discard.IsEnabled=d.undo.Count>0;
            history.IsEnabled=d.historyButton.Enabled;
            DeviceState();
            UpdateViews();
        }
    }
}
