using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal static class StudioSmoke
{
    [STAThread]
    public static void Main() { Desk.Studio.Test(); }
}

internal sealed partial class Desk
{
    internal sealed partial class Studio
    {
        static void Check(bool condition,string message)
        {
            if(!condition) throw new Exception(message);
        }
        void Render(string name,int width,int height)
        {
            Root.Measure(new Size(width,height));
            Root.Arrange(new Rect(0,0,width,height));
            Root.UpdateLayout();
            Root.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(delegate {}));
            Root.UpdateLayout();
            var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            bitmap.Render(Root);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using(var file=File.Create(Path.Combine(".build","studio-"+name+".png"))) encoder.Save(file);
        }
        static byte[] AddDemoNote(byte[] data,string title,int index,int pages)
        {
            var entry=new byte[32];
            System.Text.Encoding.ASCII.GetBytes("CP0"+index+"01").CopyTo(entry,0);
            entry[7]=5;
            entry[8]=2;
            for(int i=0;i<title.Length;i++) entry[16+i]=(byte)(title[i]==' '?15:title[i]>='A'?title[i]-'A'+26:title[i]-'0'+16);
            return new OfflinePack("demo",data).Insert(new PakNote(index,entry,new byte[256*pages]));
        }
        static void CheckHost()
        {
            using(var desk=new Desk()) {
                var view=desk.StartStudio();
                var host=desk.Controls.OfType<System.Windows.Forms.Integration.ElementHost>().Single();
                GC.KeepAlive(desk.Handle);
                GC.KeepAlive(host.Handle);
                foreach(var size in new[]{new System.Drawing.Size(1404,860),new System.Drawing.Size(1904,1040),
                    new System.Drawing.Size(1000,615),new System.Drawing.Size(1264,680)}) {
                    desk.ClientSize=size;
                    desk.PerformLayout();
                    view.Root.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(delegate {}));
                    view.Root.UpdateLayout();
                    var bounds=view.Root.TransformToAncestor(PresentationSource.FromVisual(view.Root).RootVisual)
                        .TransformBounds(new Rect(view.Root.RenderSize));
                    var pixels=Rect.Transform(bounds,PresentationSource.FromVisual(view.Root).CompositionTarget.TransformToDevice);
                    Console.WriteLine("Host {0} workspace {1}",desk.ClientSize,pixels);
                    Check(host.ClientSize==desk.ClientSize && Math.Abs(pixels.Width-host.Width)<=2 &&
                        Math.Abs(pixels.Height-host.Height)<=2 && Math.Abs(pixels.X)<=1 && Math.Abs(pixels.Y)<=1,"Workspace should fill window");
                }
            }
        }
        internal static void Test()
        {
            string dir=Path.Combine(Path.GetFullPath(".build"),"Studio-"+Guid.NewGuid().ToString("N"));
            Journal.Folder=Path.Combine(dir,"journal");
            Directory.CreateDirectory(dir);
            CheckHost();
            var data=AddDemoNote(AddDemoNote(AddDemoNote(PackFile.Format(),"DOOM 64",1,2),"FIGHTING FORCE",2,1),"ABC0",3,3);
            var raw=Enumerable.Repeat((byte)255,32768).ToArray();
            string capture=PakFiles.Save(dir,"Demo",0,45,i=>i==0?data:i==10?raw:PackFile.Format());
            var project=Project.Create(Path.Combine(dir,"MemPack02"),"MemPack02",new Collection45(capture));
            string folder=Directory.CreateDirectory(Path.Combine(dir,"Local")).FullName;
            foreach(string file in new[]{"F01P01","F01P01-copy","F01P02","F01P03","F01P09","TestCreate01"})
                File.WriteAllBytes(Path.Combine(folder,file+".mpk"),file.StartsWith("F01P01")?data:PackFile.Format());
            File.WriteAllBytes(Path.Combine(folder,"Bundle.mpk"),Enumerable.Repeat(data,4).SelectMany(b=>b).ToArray());
            using(var desk=new Desk()) {
                var ui=desk.StartStudio();
                foreach(string mode in new[]{"Offline","Backup","Restore","Maintenance","Multiple"}) {
                    ui.mode=mode;
                    ui.DeviceState();
                    var menu=ui.BuildDeviceMenu(null);
                    Check(!((MenuItem)menu.Items[3]).IsEnabled,mode+" eject disabled");
                    Check(((MenuItem)menu.Items[0]).IsEnabled==(mode=="Maintenance"),mode+" maintenance menu");
                    Check(((MenuItem)menu.Items[1]).IsEnabled==(mode=="Maintenance" || mode=="Backup" || mode=="Restore"),mode+" backup menu");
                }
                using(var panel=new MaintenanceWindow(desk,null,true)) {
                    Check(panel.Text.Contains("Project backup"),"Maintenance project tools");
                }
                ui.mode="Unified USB";
                using(var warning=EjectWarning(new Unified.EjectFailure("In use","veto 6"))) {
                    warning.StartPosition=System.Windows.Forms.FormStartPosition.Manual;
                    warning.Location=new System.Drawing.Point(-10000,-10000);
                    warning.Show();
                    var controls=warning.Controls[0].Controls;
                    var toggle=(System.Windows.Forms.Button)controls[1];
                    Check(!controls[2].Visible,"Eject details hidden initially");
                    toggle.PerformClick();
                    Check(controls[2].Visible && controls[2].Text=="veto 6","Eject details shown");
                    toggle.PerformClick();
                    Check(!controls[2].Visible,"Eject details collapse");
                }
                var unified=ui.BuildDeviceMenu(null);
                Check(((MenuItem)unified.Items[3]).IsEnabled,"Idle unified eject without project");
                ui.ejecting=true;
                Check(!ui.CanEject(),"No double eject");
                ui.ejecting=false;
                using(var busy=new System.Windows.Forms.Form()) {
                    desk.AddOwnedForm(busy);
                    Check(!ui.CanEject(),"No eject during device operation");
                    desk.RemoveOwnedForm(busy);
                }
                Check(((MenuItem)unified.Items[0]).IsEnabled && !((MenuItem)unified.Items[1]).IsEnabled,"Unified needs project for restore");
                ui.mode="Offline";
                Console.WriteLine("PASS device menu states and project backup dialog");
                ui.light=false;
                ui.Palette();
                ui.Render("empty",1100,610);
                desk.Open(true,project.Folder);
                desk.Navigate(Path.Combine(folder,"TestCreate01.mpk"));
                ui.Refresh();
                Check(ui.lists[0].Items.Count==3 && ui.files.Items.Count==7 && desk.RightPane.File.Name=="TESTCREATE01","Open");
                ui.mode="Unified USB";
                Check(((MenuItem)ui.BuildDeviceMenu(null).Items[1]).IsEnabled,"Unified restore enabled");
                using(var restore=new MaintenanceWindow(desk,desk.Backup,false,44))
                    Check(restore.Text.Contains("F05P09"),"Single restore target");
                ui.mode="Offline";
                ui.lists[0].SelectedIndex=0;
                Check(ui.copy.IsEnabled,"Copy enabled");
                ui.Render("dark",1344,756);
                var viewer=Viewer(ui.files);
                Check(viewer.VerticalOffset==viewer.ScrollableHeight,"Selected file visible");
                ui.copy.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(desk.PendingCount==1 && ui.lists[1].Items.Count==1,"Copy");
                ui.undoAction.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(desk.PendingCount==0 && ui.lists[1].Items.Count==0,"Undo");
                ui.files.SelectedIndex=0;
                Check(desk.RightPane.File.Count==4,"Combined pack");
                desk.RightPane.Controller.SelectedIndex=2;
                ui.cells[10].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(desk.LeftPane.File.Name=="F02P02" && desk.RightPane.Index==2,"Selection");
                var notes=desk.RightPane.File.Read(2).Notes.ToArray();
                desk.Apply(Simulate(desk.RightPane,desk.LeftPane,notes,true,n=>System.Windows.Forms.DialogResult.Cancel,true));
                ui.light=true;
                ui.Palette();
                ui.Refresh();
                ui.Render("light",1280,666);
                Check(desk.PendingCount==2 && ui.lists[0].Items.Count==3 && ui.lists[1].Items.Count==0,"Initialize and move");
                desk.Undo();
                Check(desk.PendingCount==0 && desk.LeftPane.File.Current.SequenceEqual(raw) && desk.RightPane.File.Read(2).Notes.Count==3,"Atomic undo");
                ui.cells[8].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(desk.LeftPane.File.Name=="F01P09" && !desk.LeftPane.File.Locked,"Compatibility");
                ui.lists[1].SelectAll();
                ui.copy.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(desk.PendingCount==1 && desk.LeftPane.File.Read(0).Notes.Count==3,"Reverse copy");
                desk.CommitAll("Selected controller to P09");
                var reopened=new Collection45(project.Folder);
                Check(reopened.Trusted && reopened.Files[8].Read(0).Notes.Count==3 &&
                    reopened.Files[10].Current.SequenceEqual(raw),"Verified project save");
                Check(File.ReadAllBytes(Path.Combine(folder,"Bundle.mpk")).SequenceEqual(
                    Enumerable.Repeat(data,4).SelectMany(x=>x)),"Source unchanged");
            }
            Console.WriteLine("PASS Studio rendering, project, local, copy, undo, P09, bundle, format and move");
        }
    }
}
