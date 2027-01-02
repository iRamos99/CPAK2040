using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

internal sealed partial class Desk
{
    internal static string Consolidate(Collection45 backup,PackFile source,int pages,int slots,string rules,
        Action<PakNote,string,string> placement=null,List<string> exclusions=null)
    {
        PakFiles.Require(backup!=null && backup.Trusted && backup.Files.Contains(source) && !source.Locked,
            "Choose an unlocked source in a verified backup.");
        var eligible=new List<OfflinePack>();
        var excluded=exclusions ?? new List<string>();
        foreach(var f in backup.Files.Where(f=>f.Name.Substring(0,3)==source.Name.Substring(0,3) &&
            f!=source && !f.Inactive && !f.Name.EndsWith("P09")))
        {
            OfflinePack p;
            string status=f.Describe(0,out p);
            if(p!=null && !f.Locked) eligible.Add(p);
            else excluded.Add(f.Name+" "+(f.Locked?"locked":status));
        }
        return source.Read(0).Preview(eligible,pages,slots,rules,placement)+
            "\r\n\r\nP09 and other folders are reserved. "+
            (excluded.Count==0?"":"Excluded   "+String.Join(", ",excluded));
    }

    internal static string CheckGroup(PackFile[] folder,int start,int width)
    {
        PakFiles.Require(folder.Length==9 && width>=1 && width<=4 && start>=0 &&
            start<=8-width,"Choose adjacent units within P01–P08.");
        var notes=new List<PakNote>();
        for(int i=start;i<start+width;i++)
        {
            var f=folder[i];
            PakFiles.Require(f.Name==folder[0].Name.Substring(0,3)+"P0"+(i+1),"Folder boundary.");
            PakFiles.Require(width==1 || !f.Locked,f.Name+" is locked.");
            OfflinePack p;
            string state=f.Describe(0,out p);
            if(width==1 && p==null) return state;
            PakFiles.Require(p!=null || state=="Erased",f.Name+" needs review.");
            if(p!=null) notes.AddRange(p.Notes);
        }
        PakFiles.Require(notes.Count<=16,"Combined directory exceeds 16 notes.");
        PakFiles.Require(notes.Select(n=>n.Key).Distinct().Count()==notes.Count,"Duplicate note identities.");
        int used=notes.Sum(n=>n.Pages);
        int capacity=125*width-2;
        PakFiles.Require(used<=capacity,"Estimated page capacity exceeded.");
        return used+"/"+capacity+" pages, "+notes.Count+"/16 notes";
    }

    void ShowLayout()
    {
        PakFiles.Require(Backup!=null && Backup.Trusted && LeftPane.File!=null,"Select a verified backup pack.");
        int start=Backup.Files.IndexOf(LeftPane.File);
        int folderIndex=start/9;
        var folder=Backup.Files.Skip(folderIndex*9).Take(9).ToArray();
#if CPAK_STUDIO
        if(DeviceTheme!=null) {
            using(var preview=new LayoutPreview(this,folder,start%9)) preview.ShowDialog(this);
            return;
        }
#endif
        using(var dialog=new Form { Text="F0"+(folderIndex+1)+"   /   Layout preview only",
            Font=Font,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(800,264),BackColor=Color.White })
        {
            var groups=Enumerable.Repeat(1,8).ToList();
            int selected=Math.Min(start%9,7);
            var diagram=new FlowLayoutPanel { WrapContents=false,Dock=DockStyle.Fill };
            var bar=Bar();
            var label=PathLabel("");
            var rows=Rows(54,76,48,68);
            rows.Padding=new Padding(8);
            dialog.Controls.Add(rows);
            rows.Controls.Add(PathLabel("Select a proposed pack. Merge with its right neighbor or split off its last unit. These are capacity estimates only."),0,0);
            rows.Controls.Add(diagram,0,1);
            rows.Controls.Add(bar,0,2);
            rows.Controls.Add(label,0,3);
            Action draw=null;
            draw=delegate {
                while(diagram.Controls.Count>0) diagram.Controls[0].Dispose();
                for(int i=0;i<groups.Count;i++)
                {
                    int pos=i;
                    var button=new Button { Width=85*groups[i]-6,Height=66,Text="P0"+(i+1)+"\r\n"+(groups[i]*32)+" KiB",
                        FlatStyle=FlatStyle.Flat,BackColor=i==selected?Ink:Color.White,ForeColor=i==selected?Color.White:Ink };
                    button.Click+=delegate { selected=pos; draw(); };
                    diagram.Controls.Add(button);
                }
                diagram.Controls.Add(new Label { Width=85,Height=66,BackColor=Color.Lavender,Text="P09\r\n32 KiB",TextAlign=ContentAlignment.MiddleCenter });
                int first=groups.Take(selected).Sum(), width=groups[selected];
                label.Text="P0"+(selected+1)+" owns units "+(first+1)+"–"+(first+width)+"   •   "+
                    CheckGroup(folder,first,width)+"\r\nNo layout writes. Expanded game support is unverified. 128 KiB is experimental.";
            };
            Add(bar,"Merge right",delegate {
                PakFiles.Require(selected+1<groups.Count,"P09 cannot be merged.");
                int width=groups[selected]+groups[selected+1];
                CheckGroup(folder,groups.Take(selected).Sum(),width);
                groups[selected]=width;
                groups.RemoveAt(selected+1);
                draw();
            });
            Add(bar,"Split",delegate {
                PakFiles.Require(groups[selected]>1,"Select a proposed merged pack.");
                groups[selected]--;
                groups.Insert(selected+1,1);
                draw();
            });
            draw();
            dialog.ShowDialog(this);
        }
    }

    void ShowPlan()
    {
        PakFiles.Require(LeftPane.File!=null,"Select a source pack on the left.");
#if CPAK_STUDIO
        if(DeviceTheme!=null) {
            using(var preview=new ConsolidationPreview(this,Backup,LeftPane.File)) preview.ShowDialog(this);
            return;
        }
#endif
        using(var dialog=new Form { Text=LeftPane.File.Name+"   /   Consolidation preview",
            Font=Font,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(745,440) })
        {
            var rows=Rows(45,34,46,-100);
            rows.Padding=new Padding(10);
            var bar=Bar();
            var pages=new NumericUpDown {Maximum=123,Width=64};
            var slots=new NumericUpDown {Maximum=16,Width=55};
            var rules=new TextBox {Dock=DockStyle.Fill};
            var output=new TextBox {Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=Color.White};
            dialog.Controls.Add(rows);
            bar.Controls.Add(new Label {Text="Reserve pages",AutoSize=true});
            bar.Controls.Add(pages);
            bar.Controls.Add(new Label {Text="Reserve notes",AutoSize=true});
            bar.Controls.Add(slots);
            Action preview=delegate {
                output.Clear();
                output.Text=Consolidate(Backup,LeftPane.File,(int)pages.Value,(int)slots.Value,rules.Text);
            };
            Add(bar,"Preview",preview);
            rows.Controls.Add(bar,0,0);
            rows.Controls.Add(PathLabel("Optional allowed destinations   GAMEHEX=F01P02,F01P03   •   Separate rules with semicolons"),0,1);
            rows.Controls.Add(rules,0,2);
            rows.Controls.Add(output,0,3);
            preview();
            dialog.ShowDialog(this);
        }
    }
    partial void Planning()
    {
        Add(layoutTools,"Consolidate...",ShowPlan);
        Add(layoutTools,"Merge / split preview...",ShowLayout);
    }
}
