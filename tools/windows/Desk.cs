using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;

internal sealed class PackTile : Button
{
    internal bool Chosen;
    internal PackFile File;
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if(File==null) {
            TextRenderer.DrawText(e.Graphics,AccessibleName.Substring(3,3),Font,ClientRectangle,Color.Gray,
                TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            return;
        }
        OfflinePack p;
        string status=File.Describe(0,out p);
        var g=e.Graphics;
        int w=Width-12;
        bool compat=File.Name.EndsWith("P09");
        g.Clear(Chosen ? Color.FromArgb(213,236,255) : compat ? Color.Lavender : Color.White);
        using(var pen=new Pen(Chosen ? Color.RoyalBlue : compat ? Color.MediumPurple : Color.LightGray,Chosen?3:1))
            g.DrawRectangle(pen,1,1,Width-3,Height-3);
        TextRenderer.DrawText(g,File.Name.Substring(3)+(File.Locked?" L":"")+(File.Changed?"*":""),Font,
            new Rectangle(1,2,Width-2,Height/2-1),Color.FromArgb(24,53,68),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        string label=p==null ? (status=="Erased"?"Blank":"Check") : p.Notes.Count==16 ? "16/16" : p.Used+"/"+p.Capacity;
        TextRenderer.DrawText(g,label,Font,new Rectangle(0,Height/2-3,Width,Height/2-5),Color.DimGray,
            TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        g.FillRectangle(Brushes.Gainsboro,6,Height-9,w,4);
        if(p==null) g.FillRectangle(status=="Erased"?Brushes.Gray:Brushes.DarkOrange,6,Height-9,w,4);
        else g.FillRectangle(p.Notes.Count==16 || p.Used==p.Capacity ? Brushes.Firebrick : p.Used>=100 ? Brushes.Goldenrod : Brushes.SeaGreen,
            6,Height-9,p.Notes.Count==16 ? w : (p.Used==0?0:Math.Max(2,w*p.Used/p.Capacity)),4);
        if(Focused) ControlPaint.DrawFocusRectangle(g,ClientRectangle);
    }
}

internal sealed class Side
{
    internal PackFile File;
    internal int Index;
    internal readonly ListView Notes=Grid(true,"Slot","Note","Game / company","Pages");
    internal readonly Label Info=new Label { Dock=DockStyle.Fill,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft };
    internal readonly FlowLayoutPanel Buttons=new FlowLayoutPanel { Dock=DockStyle.Fill };
    internal readonly ComboBox Controller=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList,Width=132,Visible=false };
    internal static ListView Grid(bool multi,params string[] titles)
    {
        var grid=new ListView { Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,MultiSelect=multi,
            HideSelection=false,HeaderStyle=ColumnHeaderStyle.Nonclickable };
        foreach(string title in titles) grid.Columns.Add(title);
        grid.Resize+=delegate {
            int n=grid.ClientSize.Width-25;
            for(int i=0;i<titles.Length;i++) grid.Columns[i].Width=Math.Max(40,n*(multi ? new[]{11,39,34,16}:new[]{55,16,29})[i]/100);
        };
        return grid;
    }
    PackFile displayed;
    byte[] bytes;
    int shownIndex;
    internal void ShowPack()
    {
        bool same=File!=null && displayed==File && bytes==File.Current && shownIndex==Index;
        displayed=File; bytes=File==null?null:File.Current; shownIndex=Index;
        if(!same) Notes.Items.Clear();
        if(File==null) { Info.Text="Select a pack above."; return; }
        OfflinePack p;
        string state=File.Describe(Index,out p);
        Info.Text=(File.Locked?"Locked   ":"")+File.Name+(File.Count==4?"   Controller "+(Index+1):"")+"   "+state+(p==null?"":"   "+(p.Capacity-p.Used)+" pages free   "+p.Notes.Count+"/16 notes");
        if(!same && p!=null) foreach(var n in p.Notes)
            Notes.Items.Add(new ListViewItem(new[]{n.Slot.ToString("00"),n.Title,n.Game,n.Pages.ToString()}) {Tag=n});
    }
}

internal sealed partial class Desk : Form
{
    internal readonly Side LeftPane=new Side(), RightPane=new Side();
    internal Collection45 Backup;
    readonly FlowLayoutPanel toolbar=Bar(), layoutTools=Bar(), browserTools=Bar();
    readonly ListView browser=Side.Grid(false,"Local file","Size","Status");
    readonly Label status=new Label { Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleLeft };
    readonly Label leftPath=PathLabel("Open a CPAK2040 backup"), rightPath=PathLabel("Open a local folder");
    readonly PackTile[] tiles=new PackTile[45];

    string directory;
    static readonly Color Ink=Color.FromArgb(20,64,76);
    static Label PathLabel(string text) { return new Label { Text=text,ForeColor=Ink,Dock=DockStyle.Fill,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft }; }
    static FlowLayoutPanel Bar() { return new FlowLayoutPanel { Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true }; }
    static TableLayoutPanel Rows(params int[] heights)
    {
        var table=new TableLayoutPanel { Dock=DockStyle.Fill,Margin=Padding.Empty,RowCount=heights.Length,ColumnCount=1 };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        foreach(int h in heights) table.RowStyles.Add(h>0?new RowStyle(SizeType.Absolute,h):new RowStyle(SizeType.Percent,-h));
        return table;
    }
    internal Desk()
    {
        Text="CPAK2040   /   Pack Manager 4.4B dev   •   v0.2";
        Font=new Font("Segoe UI",9);
        BackColor=Color.FromArgb(242,246,248);
        Size=new Size(1300,840);
        MinimumSize=new Size(1160,740);
        StartPosition=FormStartPosition.CenterScreen;
        Padding=new Padding(12);
        var frame=Rows(46,-100,32);
        Controls.Add(frame);
        frame.Controls.Add(toolbar,0,0);
        var panes=new TableLayoutPanel { ColumnCount=2,RowCount=1,Dock=DockStyle.Fill };
        panes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,53));
        panes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,47));
        frame.Controls.Add(panes,0,1);
        frame.Controls.Add(status,0,2);
        Add(toolbar,"Device / USB...",LegacyDevice);
        Add(toolbar,"Maintenance...",Maintenance);
        Add(toolbar,"Open project...",ChooseProject);
        Add(toolbar,"Open local...",PickLocal);
        ProjectButtons();
        var map=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=10,RowCount=5 };
        map.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,40));
        for(int i=0;i<9;i++) map.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/9));
        for(int f=0;f<5;f++)
        {
            map.RowStyles.Add(new RowStyle(SizeType.Percent,20));
            map.Controls.Add(PathLabel("F0"+(f+1)),0,f);
            for(int j=0;j<9;j++)
            {
                int k=f*9+j;
                var tile=tiles[k]=new PackTile { Dock=DockStyle.Fill,Enabled=false,Font=new Font("Segoe UI",8),
                    Margin=new Padding(j==8?6:1,2,1,2),AccessibleName=PakFiles.Name(k) };
                map.Controls.Add(tile,j+1,f);
                tile.Click+=delegate { LeftPane.File=tile.File; RefreshAll(); };
            }
        }
        panes.Controls.Add(Pane(LeftPane,leftPath,map,layoutTools),0,0);
        panes.Controls.Add(Pane(RightPane,rightPath,browser,browserTools),1,0);
        browser.SelectedIndexChanged+=delegate {
            RightPane.File=browser.SelectedItems.Count==1 ? (PackFile)browser.SelectedItems[0].Tag : null;
            RightPane.Index=0;
            RightPane.Controller.SelectedIndex=0;
            RefreshAll();
        };
        browserTools.Controls.Add(RightPane.Controller);
        Setup();
        RefreshAll();
    }
    Control Pane(Side pane,Label path,Control top,FlowLayoutPanel tools)
    {
        var rows=Rows(30,-56,43,42,-44,82);
        rows.Padding=new Padding(5);
        rows.BackColor=Color.White;
        rows.Margin=new Padding(4);
        Control[] parts={path,top,tools,pane.Info,pane.Notes,pane.Buttons};
        for(int i=0;i<parts.Length;i++) rows.Controls.Add(parts[i],0,i);
        return rows;
    }
    void Run(Action action)
    {
        try { action(); }
        catch(Exception e) { MessageBox.Show(this,e.Message,"Pack Manager",MessageBoxButtons.OK,MessageBoxIcon.Warning); }
    }
    Button Add(FlowLayoutPanel bar,string label,Action action)
    {
        var b=new Button { Text=label,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
            Padding=new Padding(5,3,5,3),FlatStyle=FlatStyle.Flat,BackColor=Ink,ForeColor=Color.White };
        b.Cursor=Cursors.Hand;
        b.FlatAppearance.BorderSize=0;
        bool primary=label=="Save changes" || label.StartsWith("Copy") || label.EndsWith("Copy");
        Action style=delegate {
            b.BackColor=!b.Enabled ? Color.FromArgb(226,232,235) : primary ? Color.FromArgb(0,116,105) : Ink;
            b.ForeColor=b.Enabled ? Color.White : Color.DimGray;
        };
        style();
        b.EnabledChanged+=delegate {style();};
        b.Click+=delegate { Run(action); };
        bar.Controls.Add(b);
        return b;
    }
    void LegacyDevice()
    {
        PakFiles.Require(!AllFiles().Any(f=>f.Changed),"Save or discard pending changes first.");
        using(var dialog=new PakManager()) dialog.ShowDialog(this);
    }
    void Maintenance() { OpenMaintenance(false); }
    void OpenMaintenance(bool projectTools,bool startPush=false)
    {
        if(!ResolvePending()) return;
        if(Backup!=null && Backup.Expanded) Backup.RequireStandard();
        using(var window=new MaintenanceWindow(this,Backup,projectTools,startPush)) {
            window.ShowDialog(this);
            if(window.CreatedFolder!=null) {
                Open(true,window.CreatedFolder);
                if(window.CloneSource!=null) StageClone(window.CloneSource);
            }
            else if(window.Pulled!=null) {
                foreach(var edit in window.Pulled) edit.Key.VerifiedRestore=edit.Value;
                Apply(window.Pulled);
            }
        }
    }
    void ChooseProject()
    {
        using(var d=new FolderBrowserDialog { Description="Open a project or verified backup" })
            if(d.ShowDialog(this)==DialogResult.OK) Open(true,d.SelectedPath);
    }
    internal void Open(bool left,string path)
    {
        if(!left && Backup!=null) PakFiles.Require(!SameFolder(path,Backup.Folder),"This project is already open on the left.");
        OfflinePack.Local(path);
        path=Path.GetFullPath(path);
        if(left)
        {
            PakFiles.Require(File.Exists(Path.Combine(path,"LAYOUT.txt")) ||
                Directory.GetFiles(path,"F0?P0?.MPK").Length>0,"No CPAK2040 packs or metadata found.");
            if(!ResolvePending()) return;
            var backup=new Collection45(path);
            if(SameFolder(directory,path)) {
                directory=null; browser.Items.Clear(); RightPane.File=null;
                rightPath.Text="Open a local folder";
            }
            undo.Clear();
            foreach(var f in local.Values.Where(f=>SameFolder(Path.GetDirectoryName(f.PathName),path)).ToArray())
                local.Remove(f.PathName);
            Backup=backup;
            leftPath.Text="CPAK2040    "+path;
            LeftPane.File=backup.Files[0];
        }
        else LoadLocal(path);
        RefreshAll();
    }
    void RefreshAll()
    {
        if(Backup!=null && LeftPane.File!=null && LeftPane.File.Inactive)
            LeftPane.File=Backup.Files[Backup.Files.IndexOf(LeftPane.File)/9*9];
        if(Backup!=null) for(int k=0;k<45;k++) {
            var t=tiles[k];
            t.File=Backup.Files[k]; t.Enabled=!t.File.Inactive;
            t.Chosen=t.File==LeftPane.File;
            t.Invalidate();
        }
        foreach(ListViewItem row in browser.Items)
        {
            OfflinePack p;
            var file=(PackFile)row.Tag;
            row.SubItems[2].Text=file.Count==4 ? "4 controllers" : file.Describe(0,out p);
        }
        LeftPane.ShowPack(); RightPane.ShowPack();
        status.Text=Backup==null?"Offline   •   No backup open":Backup.Trusted?"Verified backup   •   45 standard packs   •   Purple = P09":
            "Recovery only   •   "+Backup.Error;
        Updated();
    }
    partial void Setup();
    partial void Updated();
}
