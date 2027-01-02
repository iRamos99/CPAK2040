using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Documents;
using Edge=System.Windows.Controls.Dock;
using Forms=System.Windows.Forms;

internal static class DialogUI
{
    internal static void AddTo(Panel parent,FrameworkElement element,Dock dock=Edge.Top)
    {
        DockPanel.SetDock(element,dock);
        parent.Children.Add(element);
    }
    internal static DockPanel Host(Desk desk,Forms.Form window,int width,int height)
    {
        window.ClientSize=new System.Drawing.Size(width,height);
        window.StartPosition=Forms.FormStartPosition.CenterParent;
        var root=new DockPanel { LastChildFill=true,UseLayoutRounding=true };
        root.Resources.MergedDictionaries.Add(desk.DeviceTheme);
        root.SetResourceReference(Panel.BackgroundProperty,"Canvas");
        TextElement.SetFontFamily(root,new FontFamily("Segoe UI"));
        TextElement.SetFontSize(root,14);
        var host=new System.Windows.Forms.Integration.ElementHost {Dock=Forms.DockStyle.Fill,Child=root};
        window.Controls.Add(host);
        return root;
    }
    internal static TextBlock Txt(string text,string tone="Ink",double size=14,bool bold=false)
    {
        var label=new TextBlock { Text=text,FontSize=size,VerticalAlignment=VerticalAlignment.Center,
            TextWrapping=TextWrapping.Wrap,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal };
        label.SetResourceReference(TextBlock.ForegroundProperty,tone);
        return label;
    }
    internal static Border Box(UIElement child,bool card=true)
    {
        var b=new Border {Child=child,CornerRadius=new CornerRadius(card?8:0),
            BorderThickness=new Thickness(card?1:0),Padding=new Thickness(16,12,16,12)};
        b.SetResourceReference(Border.BackgroundProperty,"Surface");
        b.SetResourceReference(Border.BorderBrushProperty,"Line");
        return b;
    }
    internal static StackPanel Bar()
    {
        return new StackPanel {Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
    }
    internal static Button Command(Panel bar,string label,Action click,string glyph="",bool enabled=true,string color=null)
    {
        var b=new Button {IsEnabled=enabled,ToolTip=label,Content=label};
        if(glyph!="") {
            var content=Bar();
            var symbol=new TextBlock {Text=glyph,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=15,VerticalAlignment=VerticalAlignment.Center};
            content.Children.Add(symbol);
            if(label!="Refresh and compare" && label!="Rename device") content.Children.Add(new TextBlock {Text=label,Margin=new Thickness(7,0,0,0)});
            b.Content=content;
        }
        System.Windows.Automation.AutomationProperties.SetName(b,label);
        if(color!=null) {
            b.Foreground=Brushes.White;
            if(color=="Danger") b.Background=new SolidColorBrush(Color.FromRgb(165,54,54));
            else b.SetResourceReference(Control.BackgroundProperty,color);
        }
        b.Click+=delegate { click(); };
        bar.Children.Add(b);
        return b;
    }
    internal static Grid Columns(params double[] widths)
    {
        var grid=new Grid();
        foreach(double w in widths) grid.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(w,GridUnitType.Star)});
        return grid;
    }
    internal static void Cell(Grid grid,int column,FrameworkElement item)
    {
        Grid.SetColumn(item,column);
        grid.Children.Add(item);
    }
}
