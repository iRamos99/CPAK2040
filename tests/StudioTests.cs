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
    public static int Main(string[] args)
    {
        if(args.Length==1 && args[0]=="--verify-setup") {
            var card=SetupFirmware.StableCapture(SetupFirmware.Find(true));
            Desk.PicoSetup.VerifyNew(card);
            Console.WriteLine("PASS setup verification, 3 uncached reads, runtime and blank packs on "+card.Board);
            return 0;
        }
        try { Desk.Studio.Test(); return 0; }
        catch(Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}

internal sealed partial class Desk
{
    internal sealed partial class PicoSetup
    {
        internal static void RenderProjectSteps(Desk desk,CardSnapshot fresh,string folder)
        {
            for(int i=5;i<=7;i++) using(var wizard=new PicoSetup(desk)) {
                wizard.card=fresh;
                wizard.capture=folder;
                wizard.formatted=i==7;
                wizard.Page(i);
                MaintenanceWindow.RenderDeviceView(wizard.Root,"setup-"+i,820,520);
            }
        }
    }
    internal sealed partial class Studio
    {
        static void Check(bool condition,string message)
        {
            if(!condition) throw new Exception(message);
        }
        static void CheckSetup(Desk desk)
        {
            Action<Action> reject=run=>{
                try {run();} catch(InvalidDataException) {return;}
                throw new Exception("Expected setup rejection");
            };
            foreach(bool runtime in new[]{false,true}) {
                var bytes=SetupFirmware.Image(runtime);
                int writes=0;
                Action<string,byte[]> send=(path,data)=>{
                    writes++;
                    Check(data.SequenceEqual(bytes) && Path.GetFileName(path)==(runtime?"RUNTIME.UF2":"SETUP.UF2"),"Wrong UF2");
                };
                reject(()=>SetupFirmware.Transfer("boot",runtime,()=>"other",send));
                reject(()=>SetupFirmware.Transfer("boot",runtime,()=>null,send));
                SetupFirmware.Transfer("boot",runtime,()=>"boot",send);
                Check(writes==1,"Exactly one transfer");
                reject(()=>SetupFirmware.Transfer("boot",runtime,()=>"boot",(path,data)=>{writes++; throw new InvalidDataException();}));
                Check(writes==2,"No automatic retry");
                reject(()=>SetupFirmware.Validate(bytes,!runtime));
                bytes[12]^=1;
                reject(()=>SetupFirmware.Validate(bytes,runtime));
            }
            Check(SetupFirmware.IsBootInfo(new[]{"Board-ID: RPI-RP2"}) &&
                !SetupFirmware.IsBootInfo(new[]{"Board-ID: RPI-RP2350"}),"Bootloader identity");
            reject(()=>SetupFirmware.Single(new System.Collections.Generic.List<string>{"D","E"}));
            Check(PicoGuide.Lit(299,1,1) && !PicoGuide.Lit(300,1,1) && !PicoGuide.Lit(899,1,1)
                && PicoGuide.Lit(900,1,1) && !PicoGuide.Lit(1020,1,1),"LED timing");
            using(var guide=new PicoGuide(desk))
                MaintenanceWindow.RenderDeviceView(guide.Root,"guide",720,580);
            for(int i=0;i<=4;i++) using(var wizard=new PicoSetup(desk)) {
                wizard.Page(i);
                MaintenanceWindow.RenderDeviceView(wizard.Root,"setup-"+i,820,520);
            }
            Console.WriteLine("PASS embedded UF2 identity and bounds, bootloader guards, setup and LED guide");
        }
        void Render(string name,int width,int height)
        {
            // Settle pending ElementHost size changes before measuring the offscreen root.
            Root.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(delegate {}));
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
                // CheckHost covers the real ElementHost. Keep the bitmap root detached so
                // queued native resizes cannot reset its requested dimensions to zero.
                GC.KeepAlive(desk.browser.Handle);
                var ui=new Studio(desk);
                desk.DeviceTheme=ui.Root.Resources;
                foreach(string mode in new[]{"Offline","Backup","Restore","Maintenance","Multiple"}) {
                    ui.mode=mode;
                    ui.DeviceState();
                    var menu=ui.BuildDeviceMenu(null);
                    Check(!((MenuItem)menu.Items[5]).IsEnabled,mode+" eject disabled");
                    Check(((MenuItem)menu.Items[2]).IsEnabled==(mode=="Offline") && ((MenuItem)menu.Items[3]).IsEnabled,"Setup and guide");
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
                Check(((MenuItem)unified.Items[4]).IsEnabled && ((MenuItem)unified.Items[1]).IsEnabled &&
                    ((MenuItem)unified.Items[1]).Header.ToString().StartsWith("Resume"),"Unified resume and eject");
                using(var resume=new PicoSetup(desk,true))
                    MaintenanceWindow.RenderDeviceView(resume.Root,"setup-resume",820,520);
                CheckSetup(desk);
                ui.ejecting=true;
                Check(!ui.CanEject(),"No double eject");
                ui.ejecting=false;
                using(var busy=new System.Windows.Forms.Form()) {
                    desk.AddOwnedForm(busy);
                    Check(!ui.CanEject(),"No eject during device operation");
                    desk.RemoveOwnedForm(busy);
                }
                Check(((MenuItem)unified.Items[0]).IsEnabled && unified.Items.Count==5,"Unified manage and eject");
                ui.mode="Offline";
                Console.WriteLine("PASS device menu states and project backup dialog");
                ui.light=false;
                ui.Palette();
                ui.Refresh();
                ui.Render("empty",1010,610);
                desk.Open(true,project.Folder);
                MaintenanceWindow.CheckDeviceViews(desk,desk.Backup,dir);
                ui.light=true;
                ui.Palette();
                MaintenanceWindow.CheckDeviceViews(desk,desk.Backup,Directory.CreateDirectory(Path.Combine(dir,"light")).FullName,"-light");
                ui.light=false;
                ui.Palette();
                desk.Navigate(Path.Combine(folder,"TestCreate01.mpk"));
                ui.Refresh();
                Check(ui.lists[0].Items.Count==3 && ui.files.Items.Count==7 && desk.RightPane.File.Name=="TESTCREATE01","Open");
                ui.mode="Unified USB";
                Check(ui.replace.IsEnabled,"Local replacement enabled");
                var layout48=new OfflineLayout(desk.Backup.Files.Take(9).ToArray());
                layout48.Merge(0);
                desk.StageLayout(layout48);
                ui.Refresh();
                ui.Render("expanded",1344,756);
                Check(Grid.GetColumnSpan(ui.cells[0])==2 && ui.cells[7].Visibility==Visibility.Collapsed &&
                    Grid.GetColumn(ui.cells[8])==9 && !ui.push.IsEnabled,"Expanded geometry and deployment guard");
                desk.Undo();
                ui.Refresh();
                Check(Grid.GetColumnSpan(ui.cells[0])==1 && ui.cells[7].Visibility==Visibility.Visible,"Restore standard geometry");
                desk.StageReplacement(PackFile.Format(),"sample.mpk",message=>true);
                Check(desk.PendingCount==1,"Local replacement staged");
                using(var review=new SaveReview(desk,new[]{desk.LeftPane.File},f=>true,Desk.Summary)) {
                    Check(review.Revision.MaxLength==240 && review.Files.Items.Count==1,"Project revision field");
                    MaintenanceWindow.RenderDeviceView(review.Root,"save",900,438);
                    review.Revision.Text="  Update notes  ";
                    Check(review.Message=="Update notes","Revision text");
                }
                desk.Undo();
                ui.Refresh();
                Check(desk.PendingCount==0,"Local replacement undone");
                desk.StageReplacement(PackFile.Format(),"cancel.mpk",message=>false);
                Check(desk.PendingCount==0,"Cancel replacement");
                desk.LeftPane.File.Locked=true;
                try { desk.StageReplacement(PackFile.Format(),"locked.mpk",message=>true); Check(false,"Lock bypass"); }
                catch(InvalidDataException) {}
                desk.LeftPane.File.Locked=false;
                ui.mode="Offline";
                ui.lists[0].SelectedIndex=0;
                Check(ui.copy.IsEnabled,"Copy enabled");
                ui.Render("dark",1344,756);
                var viewer=Viewer(ui.files);
                Check(viewer.VerticalOffset==viewer.ScrollableHeight,"Selected file visible, offset "+
                    viewer.VerticalOffset+" of "+viewer.ScrollableHeight+", root "+ui.Root.RenderSize);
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
                using(var review=new SaveReview(desk,new[]{desk.LeftPane.File,desk.RightPane.File},desk.Backup.Files.Contains,Desk.Summary)) {
                    MaintenanceWindow.RenderDeviceView(review.Root,"save-light",900,490);
                    Check(review.Files.Items.Count==2 && review.Revision.Parent!=null,"Mixed project and local review");
                }
                using(var review=new SaveReview(desk,new[]{desk.RightPane.File},f=>false,Desk.Summary))
                    Check(review.Revision.Parent==null && review.Message=="","Local-only review");
                desk.Undo();
                Check(desk.PendingCount==0 && desk.LeftPane.File.Current.SequenceEqual(raw) && desk.RightPane.File.Read(2).Notes.Count==3,"Atomic undo");
                ui.cells[8].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(desk.LeftPane.File.Name=="F01P09" && !desk.LeftPane.File.Locked,"Compatibility");
                ui.lists[1].SelectAll();
                ui.copy.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(desk.PendingCount==1 && desk.LeftPane.File.Read(0).Notes.Count==3,"Reverse copy");
                string recovery=desk.CommitAll("Selected controller to P09");
                using(var saved=new SaveConfirmation(desk,1,desk.Backup.Project,recovery)) {
                    Check(saved.Folders.Children.Count==2,"Project and metadata recovery folders");
                    MaintenanceWindow.RenderDeviceView(saved.Root,"saved-light",540,304);
                }
                ui.light=false;
                ui.Palette();
                using(var saved=new SaveConfirmation(desk,1,desk.Backup.Project,recovery)) {
                    MaintenanceWindow.RenderDeviceView(saved.Root,"saved-dark",540,304);
                }
                ui.light=true;
                ui.Palette();
                var reopened=new Collection45(project.Folder);
                Check(reopened.Trusted && reopened.Files[8].Read(0).Notes.Count==3 &&
                    reopened.Files[10].Current.SequenceEqual(raw),"Verified project save");
                var clone=Project.Create(Path.Combine(dir,"NewDestination"),"Destination",null);
                Pairing.Bind(clone.Project,"0123456789ABCDEF","Destination",true);
                var baseline=Pairing.Load(clone.Project).Verified;
                desk.Open(true,clone.Folder);
                desk.StageClone(reopened);
                Check(desk.PendingCount>0 && desk.Backup.Files[0].Current.SequenceEqual(data),"Clone stage");
                desk.Undo();
                Check(desk.PendingCount==0 && Pairing.Load(desk.Backup.Project).Verified==baseline,"Clone undo retains baseline");
                desk.StageClone(reopened);
                desk.CommitAll("Apply clone");
                Check(Pairing.Load(new Collection45(clone.Folder).Project).Verified==baseline &&
                    new Collection45(project.Folder).Project.Head.SequenceEqual(reopened.Project.Head),"Independent clone");
                Check(File.ReadAllBytes(Path.Combine(folder,"Bundle.mpk")).SequenceEqual(
                    Enumerable.Repeat(data,4).SelectMany(x=>x)),"Source unchanged");
            }
            Console.WriteLine("PASS Studio rendering, project, local, copy, undo, P09, bundle, format and move");
        }
    }
}

internal sealed partial class MaintenanceWindow
{
    internal static void RenderDeviceView(FrameworkElement root,string name,int width,int height)
    {
        root.Measure(new Size(width,height));
        root.Arrange(new Rect(0,0,width,height));
        root.UpdateLayout();
        var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        bitmap.Render(root);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using(var stream=File.Create(Path.Combine(".build","studio-"+name+".png"))) encoder.Save(stream);
    }

    internal static void CheckDeviceViews(Desk desk,Collection45 source,string dir,string suffix="")
    {
        using(var plan=new ConsolidationPreview(desk,source,source.Files[0])) {
            PakFiles.Require(plan.Placed==3,"Expected three placements");
            RenderDeviceView(plan.Root,"consolidate"+suffix,920,555);
            plan.Slots.Text="16";
            plan.Preview();
            PakFiles.Require(plan.Placed==0,"Reserved note slots");
            plan.Pages.Text="124";
            plan.Preview();
            PakFiles.Require(plan.Placed==0,"Invalid reserve");
        }
        var folder=source.Files.Take(9).ToArray();
        using(var layout=new LayoutPreview(desk,folder,0)) {
            PakFiles.Require(layout.Merge.IsEnabled && !layout.Split.IsEnabled,"Initial layout");
            layout.Merge.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            RenderDeviceView(layout.Root,"layout"+suffix,920,470);
            PakFiles.Require(layout.Split.IsEnabled,"Preview merge");
            layout.Split.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            PakFiles.Require(!layout.Split.IsEnabled && !source.Files.Any(f=>f.Changed),"Preview isolation");
        }
        using(var last=new LayoutPreview(desk,folder,7))
            PakFiles.Require(!last.Merge.IsEnabled,"P09 boundary");
        var image=new byte[CardSnapshot.FlashSize];
        var report=new byte[64];
        System.Text.Encoding.ASCII.GetBytes("CPAK46U1ABCDEFGH").CopyTo(report,0);
        uint[] fields={2097152,0x98000,32768,45,1,0,0,7,1};
        for(int i=0;i<fields.Length;i++) BitConverter.GetBytes(fields[i]).CopyTo(report,16+i*4);
        for(int i=0x8b000;i<0x95000;i++) image[i]=255;
        foreach(int offset in new[]{0x95000,0x96000}) {
            System.Text.Encoding.ASCII.GetBytes("LAY\x01").CopyTo(image,offset);
            image[offset+4]=1;
            for(int j=8;j<13;j++) image[offset+j]=255;
            BitConverter.GetBytes(CardSnapshot.Crc(image,offset,252)).CopyTo(image,offset+252);
        }
        var empty=PackFile.Format();
        for(int i=0;i<45;i++) empty.CopyTo(image,CardSnapshot.Start+i*32768);
        BitConverter.GetBytes(CardSnapshot.Crc(image,0,image.Length)).CopyTo(report,40);
        BitConverter.GetBytes(CardSnapshot.Crc(report,0,60)).CopyTo(report,60);
        var device=new CardSnapshot(report,image);
        if(suffix=="") {
            var blank=(byte[])image.Clone();
            var info=(byte[])report.Clone();
            info[8]=99;
            info[44]=(byte)(SetupFirmware.ExpandedRelease?15:7);
            for(int i=CardSnapshot.Start;i<blank.Length;i++) blank[i]=255;
            var runtime=SetupFirmware.Image(true);
            for(int i=0;i<runtime.Length/512;i++) Buffer.BlockCopy(runtime,512*i+32,blank,256*i,256);
            BitConverter.GetBytes(CardSnapshot.Crc(blank,0,blank.Length)).CopyTo(info,40);
            BitConverter.GetBytes(CardSnapshot.Crc(info,0,60)).CopyTo(info,60);
            var fresh=new CardSnapshot(info,blank);
            int reads=0;
            SetupFirmware.CheckReads(fresh,()=>{reads++; return blank;});
            PakFiles.Require(reads==3,"Expected three stability reads");
            reads=0;
            try {
                SetupFirmware.CheckReads(fresh,()=>++reads==2?image:blank);
                throw new Exception("Unstable flash accepted");
            } catch(InvalidDataException) { PakFiles.Require(reads==2,"Must stop on first mismatch"); }
            Desk.PicoSetup.VerifyNew(fresh);
            var initial=fresh.Save(dir);
            var dest=Path.Combine(dir,"Wizard");
            try {
                Desk.PicoSetup.CreatePaired(fresh,device,initial,dest,"Wrong board");
                throw new Exception("Changed board accepted");
            } catch(InvalidDataException) {}
            Desk.PicoSetup.CreatePaired(fresh,fresh,initial,dest,"New Pico");
            using(var setupDesk=new Desk()) {
                setupDesk.DeviceTheme=desk.DeviceTheme;
                setupDesk.Open(true,dest);
                var setupBaseline=Pairing.Load(setupDesk.Backup.Project).Verified;
                Desk.PicoSetup.PreparePacks(setupDesk,fresh);
                Desk.PicoSetup.RenderProjectSteps(setupDesk,fresh,initial);
                var updated=new Collection45(dest);
                PakFiles.Require(fresh.Differences(updated).Length==45 && fresh.Differences(new Collection45(initial)).Length==0 &&
                    Pairing.Load(updated.Project).Verified==setupBaseline,"Wizard initialization must retain initial backup and baseline.");
            }
            Console.WriteLine("PASS simulated setup backup, board change rejection, pairing, format and save 45");
        }
        var saved=device.Save(dir);
        var local=Project.Create(Path.Combine(dir,"device-demo"),"Test Pico 01",new Collection45(saved));
        PakFiles.Require(!Pairing.VerifyMatch(device,local),"Unexpected auto-pair");
        Pairing.Bind(local.Project,device.Board,"Pico 9F2B",false);
        PakFiles.Require(Pairing.VerifyMatch(device,local),"Expected automatic verification");
        var baseline=Pairing.Load(local.Project).Verified;
        Pairing.Bind(local.Project,device.Board,"Test Pico",false);
        PakFiles.Require(Pairing.Load(local.Project).Verified==baseline,"Rename changed baseline");
        foreach(int index in new[]{0,22,44}) local.Files[index].Current=source.Files[0].Current;
        SaveSession.Commit(local,local.Files,null);
        local=new Collection45(local.Folder);
        PakFiles.Require(!Pairing.VerifyMatch(device,local) && Pairing.Load(local.Project).Verified==baseline,"Differences changed baseline");
        using(var deviceWindow=new MaintenanceWindow(desk,local)) {
            deviceWindow.BindCapture(device,saved);
            deviceWindow.captured="12:30:00";
            deviceWindow.RenderDevice();
            var changes=device.Changes(local,Pairing.Load(local.Project));
            PakFiles.Require(changes.Count==3 && Strip(changes).Children.Count==45,"Device comparison");
            RenderDeviceView(deviceWindow.view,"manage"+suffix,1000,620);
            using(var confirm=new System.Windows.Forms.Form {Text="Confirm physical write"}) {
                deviceWindow.BuildReview(confirm,local,false);
                RenderDeviceView((FrameworkElement)((System.Windows.Forms.Integration.ElementHost)confirm.Controls[0]).Child,"confirm"+suffix,840,580);
            }
            report[8]++;
            BitConverter.GetBytes(CardSnapshot.Crc(report,0,60)).CopyTo(report,60);
            var other=new CardSnapshot(report,image);
            PakFiles.Require(!Pairing.VerifyMatch(other,local),"Wrong-board verification");
            deviceWindow.BindCapture(other,saved);
            deviceWindow.RenderDevice();
            RenderDeviceView(deviceWindow.view,"different"+suffix,800,490);
        }
        Console.WriteLine("PASS device view, strip, automatic verification, alias, physical review and wrong Pico");
    }
}
