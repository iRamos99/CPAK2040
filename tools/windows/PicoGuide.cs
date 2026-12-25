using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Forms=System.Windows.Forms;
using Edge=System.Windows.Controls.Dock;

internal sealed class PicoGuide : Forms.Form
{
    internal readonly DockPanel Root;
    internal static bool Lit(int ms,int folder,int pack)
    {
        int start=folder*600+300;
        return ms<folder*600 ? ms%600<300 : ms>=start && ms<start+pack*240 && (ms-start)%240<120;
    }

    internal PicoGuide(Desk desk)
    {
        Text="CPAK2040   /   Navigation & LED guide";
        MinimumSize=new System.Drawing.Size(610,450);
        Root=DialogUI.Host(desk,this,720,580);
        var footer=DialogUI.Bar();
        footer.HorizontalAlignment=HorizontalAlignment.Right;
        DialogUI.Command(footer,"Done",Close,"",true,"Primary").IsCancel=true;
        DialogUI.AddTo(Root,DialogUI.Box(footer,false),Edge.Bottom);
        var body=new StackPanel {Margin=new Thickness(18)};
        Root.Children.Add(new ScrollViewer {Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        body.Children.Add(DialogUI.Txt("BOOTSEL controls","Ink",19,true));
        body.Children.Add(DialogUI.Txt("Tap for less than 350 ms. Leave at least 350 ms between separate commands.","Muted"));
        var commands=new StackPanel();
        var card=DialogUI.Box(commands);
        card.Margin=new Thickness(0,12,0,16);
        body.Children.Add(card);
        Action<StackPanel,string,string> row=(panel,key,value)=>{
            var line=new DockPanel {Margin=new Thickness(0,3,0,3)};
            var label=DialogUI.Txt(key,"Blue",14,true);
            label.Width=168;
            DialogUI.AddTo(line,label,Edge.Left);
            line.Children.Add(DialogUI.Txt(value));
            panel.Children.Add(line);
        };
        row(commands,"1 tap","Next pack in this folder, wrapping to P01");
        row(commands,"2 / 3 taps","Next / previous folder, starting at P01");
        row(commands,"4 taps","Select compatibility pack P09");
        row(commands,"Hold 2 seconds","Release at the blink for unified USB. Use standalone only.");
        row(commands,"Hold while plugging in","Enter the RPI-RP2 bootloader for installation");
        body.Children.Add(DialogUI.Txt("Startup sequence","Ink",17,true));
        body.Children.Add(DialogUI.Txt("Count slow blinks for the folder, then fast blinks for the pack.","Muted"));
        var bar=DialogUI.Bar();
        bar.Margin=new Thickness(0,10,0,12);
        body.Children.Add(bar);
        var led=new System.Windows.Shapes.Ellipse {Width=18,Height=18,Fill=Brushes.SlateGray,Margin=new Thickness(4,0,14,0)};
        bar.Children.Add(led);
        int f=1,p=1;
        var timer=new Forms.Timer {Interval=20};
        var watch=new System.Diagnostics.Stopwatch();
        Action stop=()=>{timer.Stop(); led.Fill=Brushes.SlateGray;};
        Disposed+=delegate {timer.Dispose();};
        timer.Tick+=delegate {
            int ms=(int)watch.ElapsedMilliseconds;
            led.Fill=Lit(ms,f,p)?Brushes.LimeGreen:Brushes.SlateGray;
            if(ms>=f*600+300+p*240) stop();
        };
        foreach(bool folder in new[]{true,false}) {
            var label=DialogUI.Txt(folder?"Folder 01":"Pack 01","Ink",14,true);
            label.Width=78;
            label.TextAlignment=TextAlignment.Center;
            Action<int> change=delta=>{
                stop();
                if(folder) f=(f+4+delta)%5+1; else p=(p+8+delta)%9+1;
                label.Text=(folder?"Folder ":"Pack ")+(folder?f:p).ToString("00");
            };
            DialogUI.Command(bar,"−",()=>change(-1));
            bar.Children.Add(label);
            DialogUI.Command(bar,"+",()=>change(1));
        }
        DialogUI.Command(bar,"Replay",()=>{watch.Restart(); timer.Start();},"\uE768",true,"Primary");
        var signals=new StackPanel();
        body.Children.Add(DialogUI.Box(signals));
        row(signals,"Slow / fast","Folder / pack selection confirmed");
        row(signals,"Solid while saving","Wait for completion before disconnecting.");
        row(signals,"Provisioning only","Repeating half-second pulses mean success. Stop if solid.");
        body.Children.Add(DialogUI.Txt("Keep the Pico disconnected from the N64 controller whenever using USB.","Warn",13,true));
    }
}
