using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Forms=System.Windows.Forms;
using Edge=System.Windows.Controls.Dock;

internal sealed partial class Desk
{
    void SetupNewPico(bool resume)
    {
        if(!ResolvePending()) return;
        using(var setup=new PicoSetup(this,resume)) {
            if(setup.ShowDialog(this)==Forms.DialogResult.Yes) OpenMaintenance(false,true);
        }
    }

    internal sealed partial class PicoSetup : Forms.Form
    {
        internal readonly DockPanel Root;
        readonly Desk desk;
        readonly StackPanel steps=new StackPanel(),body=new StackPanel();
        readonly TextBlock status=DialogUI.Txt("","Blue",14,true);
        readonly Forms.Timer timer=new Forms.Timer {Interval=750};
        readonly Forms.Timer animation=new Forms.Timer {Interval=25};
        readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
        readonly System.Windows.Shapes.Ellipse led=new System.Windows.Shapes.Ellipse {
            Width=14,Height=14,Margin=new Thickness(0,0,10,0)
        };
        readonly Button next,skip,cancel;
        readonly TextBox alias=new TextBox {MaxLength=80,Padding=new Thickness(8)};
        readonly TextBox projectName=new TextBox {MaxLength=120,Padding=new Thickness(8)};
        CheckBox consent;
        string target,capture;
        CardSnapshot card;
        bool busy,checking,formatted;
        int stage;
        static readonly string[] titles={"Prepare","Initialize","Check LED","Install firmware","Connect","Create project","Prepare packs","Finish"};

        readonly bool resume;
        internal PicoSetup(Desk owner,bool resume=false)
        {
            this.resume=resume;
            desk=owner;
            Text="CPAK2040   /   Set up a new Pico";
            MinimumSize=new System.Drawing.Size(730,460);
            Root=DialogUI.Host(desk,this,820,520);
            var bar=new DockPanel();
            var actions=DialogUI.Bar();
            skip=DialogUI.Command(actions,"Skip",Skip);
            next=DialogUI.Command(actions,"Continue",Advance,"",true,"Primary");
            DialogUI.AddTo(bar,actions,Edge.Right);
            var left=DialogUI.Bar();
            cancel=DialogUI.Command(left,"Cancel",Close);
            bar.Children.Add(left);
            DialogUI.AddTo(Root,DialogUI.Box(bar,false),Edge.Bottom);
            var side=DialogUI.Box(steps,false);
            side.Width=190;
            DialogUI.AddTo(Root,side,Edge.Left);
            var panel=new StackPanel {Margin=new Thickness(22)};
            panel.Children.Add(body);
            var info=DialogUI.Box(status);
            info.Margin=new Thickness(0,16,0,0);
            panel.Children.Add(info);
            Root.Children.Add(new ScrollViewer {Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            timer.Tick+=delegate {Scan();};
            Shown+=delegate {timer.Start();};
            FormClosing+=(s,e)=>{if(busy) e.Cancel=true;};
            animation.Tick+=delegate {
                int ms=(int)(clock.ElapsedMilliseconds%2400);
                bool lit=stage==2 ? clock.ElapsedMilliseconds%1000<500 : PicoGuide.Lit(ms,1,1);
                led.Fill=lit?System.Windows.Media.Brushes.LimeGreen:System.Windows.Media.Brushes.SlateGray;
            };
            Disposed+=delegate {timer.Dispose(); animation.Dispose();};
            Page(resume?4:0);
        }
        void Say(string text,string tone="Ink",int size=15)
        {
            var line=DialogUI.Txt(text,tone,size,size>15);
            line.Margin=new Thickness(0,0,0,12);
            body.Children.Add(line);
        }
        void RequireConsent(string text)
        {
            consent=new CheckBox {Content=DialogUI.Txt(text,"Ink",14,true),VerticalContentAlignment=VerticalAlignment.Center};
            consent.Checked+=delegate {EnableNext();};
            consent.Unchecked+=delegate {EnableNext();};
            body.Children.Add(consent);
        }
        bool NeedsDrive {get {return stage==1 || stage==3 || stage==4;}}
        void EnableNext()
        {
            next.IsEnabled=!busy && (!NeedsDrive || target!=null) && (consent==null || consent.IsChecked==true);
            skip.IsEnabled=!busy && (stage!=0 || consent.IsChecked==true);
            cancel.IsEnabled=!busy;
        }
        void Example(string text)
        {
            var bar=DialogUI.Bar();
            bar.Margin=new Thickness(0,0,0,14);
            if(led.Parent!=null) ((Panel)led.Parent).Children.Remove(led);
            bar.Children.Add(led);
            bar.Children.Add(DialogUI.Txt(text,"Muted",13));
            body.Children.Add(bar);
            clock.Restart();
            animation.Start();
        }
        void BoardDiagram()
        {
            var diagram=new Canvas {Width=430,Height=86,HorizontalAlignment=HorizontalAlignment.Left};
            Action<int,int,int,int,string> block=(x,y,w,h,color)=>{
                var shape=new Border {Width=w,Height=h,CornerRadius=new CornerRadius(3),
                    Background=(System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString(color)};
                Canvas.SetLeft(shape,x);
                Canvas.SetTop(shape,y);
                diagram.Children.Add(shape);
            };
            block(40,4,154,66,"#116450");
            for(int pin=0;pin<20;pin++) foreach(int y in new[]{6,63}) block(42+pin*7, y,4,4,"#CABB82");
            block(33,25,22,24,"#CCD7DE");
            block(65,21,13,13,"#F6F8FA");
            block(47,52,6,6,"#76FF85");
            block(106,26,23,23,"#1A232D");
            var key=DialogUI.Txt("USB on the left\nWhite button    BOOTSEL\nGreen light       Onboard LED","Muted",13);
            Canvas.SetLeft(key,215);
            Canvas.SetTop(key,10);
            diagram.Children.Add(key);
            body.Children.Add(diagram);
        }
        void Label(Button button,string label)
        {
            button.Content=button.ToolTip=label;
            System.Windows.Automation.AutomationProperties.SetName(button,label);
        }
        internal void Page(int number)
        {
            stage=number;
            animation.Stop();
            target=null;
            consent=null;
            body.Children.Clear();
            steps.Children.Clear();
            for(int i=0;i<titles.Length;i++) {
                var item=DialogUI.Txt((i<number?"✓":(i+1).ToString("00"))+"    "+titles[i],
                    i<number?"Good":i==number?"Blue":"Muted",14,i==number);
                item.Margin=new Thickness(0,10,0,10);
                steps.Children.Add(item);
            }
            skip.Visibility=number==0 || number==6 || (number==7 && formatted)?Visibility.Visible:Visibility.Collapsed;
            cancel.Visibility=number==7?Visibility.Collapsed:Visibility.Visible;
            Label(skip,number==0?"Already initialized…":number==6?"Leave blank":"Open project");
            Label(next,"Continue");
            status.Text="";
            status.ToolTip=null;
            switch(number) {
            case 0:
                Say("Set up a new Pico","Ink",22);
                BoardDiagram();
                Say("Use one original 2 MiB Raspberry Pi Pico (RP2040) and a USB data cable. Locate BOOTSEL beside the USB connector and the onboard LED.");
                Say("Use a genuine Raspberry Pi Pico. Disconnect the controller and all other Picos before USB use.","Warn");
                Say("For a used or unknown board, cancel and verify a backup before considering any firmware change.");
                RequireConsent("This is a new Pico with no existing saves.");
                status.Text="Two installations, each requiring your approval. No downloads needed.";
                break;
            case 1: case 3:
                bool runtime=number==3;
                Say(runtime?"Install runtime firmware":"Initialize storage layout","Ink",22);
                Say(runtime?"Reconnect the same Pico while holding BOOTSEL.":"Hold BOOTSEL while plugging the Pico into USB.");
                Say("Release when RPI-RP2 appears. Cancel any Windows repair or format prompt.");
                Say(runtime?SetupFirmware.ReleaseLabel+"    /    45 standard packs at setup":"Provisioning utility    /    45 physical units","Blue",16);
                Say("Keep USB connected during installation. The drive should disappear as the Pico restarts.","Warn");
                RequireConsent(runtime?"This is the same Pico that completed initialization.":"I approve one-time provisioning of this new Pico.");
                Label(next,runtime?"Install firmware":"Initialize Pico");
                status.Text="Waiting for RPI-RP2…";
                break;
            case 2:
                Say("Check the onboard LED","Ink",22);
                Example("Example    /    Repeating provisioning pulses");
                Say("Wait for repeating half-second pulses. A persistent solid LED or missing pulses means you must stop and investigate.","Warn");
                Say("After the success pattern, unplug the Pico. Leave it disconnected until the next step.");
                RequireConsent("I saw the repeating pulses on this new Pico and unplugged it.");
                status.Text="The drive disappearing alone does not confirm initialization.";
                break;
            case 4:
                Say(resume?"Resume new Pico setup":"Connect to Pack Manager","Ink",22);
                if(resume) {
                    Say("For a new, unpaired Pico already running "+SetupFirmware.ReleaseLabel+". Keep CPAK46USB connected. This skips both firmware installations.");
                    Say("For an existing device, use Manage device instead.","Warn");
                } else {
                    Example("Example on repeat    /    F01P01 plays once at startup");
                    Say("Wait for one slow blink, a pause and one fast blink (F01P01). Stop if the LED stays solid or the board enters recovery.");
                    Say("Hold BOOTSEL until the blink at two seconds. Release and wait for CPAK46USB. Cancel any Windows format prompt.");
                }
                Say("Verify all 45 packs and compare three uncached flash reads. A private recovery copy will be saved locally.","Muted");
                Label(next,"Verify Pico");
                status.Text="Waiting for CPAK46USB…";
                break;
            case 5:
                Say("Back up as a project","Ink",22);
                Say("Pico "+card.Board+"    /    F01P01","Good",16);
                Say(SetupFirmware.ReleaseLabel+"    /    62.5 MHz flash    /    3 reads matched");
                alias.Text="Pico "+card.Board.Substring(12);
                projectName.Text=alias.Text;
                foreach(var field in new[]{alias,projectName}) {
                    Say(field==alias?"Device alias":"Project name","Muted");
                    field.SetResourceReference(Control.ForegroundProperty,"Ink");
                    field.SetResourceReference(Control.BackgroundProperty,"Raised");
                    field.Margin=new Thickness(0,0,0,10);
                    body.Children.Add(field);
                }
                Say("Choose a parent folder to create, pair and open the project.");
                status.Text="Verified recovery copy saved. Cancel here to skip project creation.";
                status.ToolTip=capture;
                Label(next,"Backup as project…");
                break;
            case 6:
                Say("Prepare your packs","Ink",22);
                Say("45 blank packs detected. Format all 45 to create empty Controller Pak filesystems and save a new local revision.");
                Say("Your original backup is preserved. Writing to the Pico requires a separate review and confirmation.","Muted");
                status.Text="Project created    /    "+desk.Backup.Project.Name;
                Label(next,"Format and save locally");
                break;
            case 7:
                Say("Project ready","Good",22);
                Say("Pico "+card.Board+"    /    "+SetupFirmware.ReleaseLabel);
                Say("Project    /    "+desk.Backup.Project.Name);
                Say("45 packs verified against the initial backup. Device selection F01P01.");
                Say("After push and verification, eject and reconnect normally. Tap once to select P02, wait 5 seconds, then reconnect to confirm F01P02 before console use.","Warn");
                Say(formatted?"45 packs formatted locally. Review the push to initialize the physical packs. Keep USB connected through verification.":"The physical packs remain blank. Use Format all unformatted packs from the project menu when ready.");
                status.Text=formatted?"Local revision saved    /    Device write pending":"Backup complete    /    Formatting skipped";
                Label(next,formatted?"Review push…":"Open project");
                break;
            }
            EnableNext();
        }
        async void Scan()
        {
            if(busy || checking || !NeedsDrive) return;
            checking=true;
            int current=stage;
            try {
                string root=await Task.Run(()=>SetupFirmware.Find(current==4));
                if(IsDisposed || busy || current!=stage) return;
                if(target!=null && root!=target && consent!=null) consent.IsChecked=false;
                target=root;
                string name=current==4?"CPAK46USB":"RPI-RP2";
                status.Text=root==null?"Waiting for "+name+"…":name+"    /    "+root+"    Ready";
            } catch(Exception ex) {
                if(!IsDisposed && !busy && current==stage) {
                    target=null;
                    if(consent!=null) consent.IsChecked=false;
                    status.Text=ex.Message;
                }
            } finally {checking=false; if(!IsDisposed) EnableNext();}
        }
        void Skip()
        {
            if(stage==0) Page(2);
            else if(stage==6) Page(7);
            else Close();
        }
        async void Advance()
        {
            if(busy || !next.IsEnabled) return;
            busy=true;
            EnableNext();
            bool stop=false;
            try {
                switch(stage) {
                case 0: Page(1); break;
                case 1: case 3:
                    bool runtime=stage==3;
                    stop=true;
                    status.Text="Transferring firmware. Keep USB connected…";
                    await Task.Run(()=>SetupFirmware.Install(target,runtime));
                    Page(stage+1);
                    break;
                case 2:
                    PakFiles.Require(await Task.Run(()=>SetupFirmware.Find(false))==null,"Unplug the initialized Pico before continuing.");
                    Page(3);
                    break;
                case 4:
                    status.Text="Checking three full flash reads. Keep USB connected…";
                    await Task.Run(()=>{
                        card=SetupFirmware.StableCapture(target);
                        capture=card.Save(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CPAK2040","Captures"));
                        VerifyNew(card);
                    });
                    Page(5);
                    break;
                case 5:
                    string name=alias.Text.Trim();
                    PakFiles.Require(name.Length>0 && !name.Any(Char.IsControl),"Enter a device alias.");
                    string title=projectName.Text.Trim();
                    PakFiles.Require(title.Length>0 && !title.EndsWith(".") && title.IndexOfAny(Path.GetInvalidFileNameChars())<0,
                        "Use a valid new project folder name.");
                    string dest;
                    using(var choose=new Forms.FolderBrowserDialog {Description="Choose the parent folder for "+title}) {
                        if(choose.ShowDialog(this)!=Forms.DialogResult.OK) return;
                        dest=Path.Combine(choose.SelectedPath,title);
                    }
                    PakFiles.Require(!Directory.Exists(dest) && !File.Exists(dest),"Choose a new project name or folder.");
                    stop=true;
                    status.Text="Verifying the same device and creating your project…";
                    await Task.Run(()=>CreatePaired(card,CardSnapshot.Capture(),capture,dest,name));
                    desk.Open(true,dest);
                    Page(6);
                    break;
                case 6:
                    stop=true;
                    PreparePacks(desk,card);
                    formatted=true;
                    Page(7);
                    break;
                case 7:
                    busy=false;
                    DialogResult=formatted?Forms.DialogResult.Yes:Forms.DialogResult.OK;
                    break;
                }
            } catch(Exception ex) {
                status.Text=ex.Message;
                if(stop) {
                    bool transfer=stage==1 || stage==3;
                    animation.Stop();
                    stage=-1;
                    next.Visibility=skip.Visibility=Visibility.Collapsed;
                    Label(cancel,"Close");
                    body.Children.Clear();
                    Say("Setup stopped","Warn",22);
                    Say(transfer?"Transfer outcome uncertain. Do not repeat provisioning. Keep USB connected and check the LED before troubleshooting.":"Inspect the recovery copy and project before continuing. No pack writes were requested.");
                }
            } finally {busy=false; if(!IsDisposed) EnableNext();}
        }
        internal static void CreatePaired(CardSnapshot card,CardSnapshot live,string capture,string dest,string name)
        {
            PakFiles.Require(live.Board==card.Board && live.Report.SequenceEqual(card.Report) &&
                live.Flash.SequenceEqual(card.Flash),"Device changed. Stop setup.");
            var source=new Collection45(capture);
            PakFiles.Require(source.Trusted && card.Differences(source).Length==0,"Capture changed.");
            var copy=Project.Create(dest,Path.GetFileName(dest),source);
            PakFiles.Require(card.Differences(copy).Length==0,"Backup verification failed.");
            Pairing.Bind(copy.Project,card.Board,name,true);
        }
        internal static void PreparePacks(Desk desk,CardSnapshot card)
        {
            PakFiles.Require(desk.PendingCount==0 && card.Differences(desk.Backup).Length==0,"Project changed. Review it before formatting.");
            desk.FormatUnformatted(message=>true);
            PakFiles.Require(desk.PendingCount==45,"Unexpected pack count. Review pending edits.");
            desk.CommitAll("Initialize 45 blank packs");
        }
        internal static void VerifyNew(CardSnapshot snapshot)
        {
            PakFiles.Require(snapshot.LayoutWrites==SetupFirmware.ExpandedRelease && snapshot.Generation==1 &&
                snapshot.Masks.All(mask=>mask==255),"Initial layout differs from the expected 45 standard Paks.");
            byte[] runtime=SetupFirmware.Image(true);
            for(int i=0;i<runtime.Length/512;i++)
                for(int j=0;j<256;j++)
                    PakFiles.Require(snapshot.Flash[i*256+j]==runtime[i*512+32+j],"Runtime readback mismatch. Stop setup.");
            PakFiles.Require(Pairing.Previous(snapshot.Board,"")=="","This Pico was paired before. Stop and use Manage device.");
            PakFiles.Require(Enumerable.Range(0,45).All(i=>snapshot.Pack(i).All(b=>b==255)),
                "Unexpected pack data. Recovery copy saved. Stop setup and inspect using Manage device.");
        }
    }
}
