using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

// A crash may interrupt a group of individually atomic replacements. Publish
// the list only after preparing every verified backup and before replacing
// any working file. No rollback is run automatically from an untrusted path.
internal static class Journal
{
    internal static string Folder=Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData),"CPAK2040","Transactions");
    internal static string Pending { get { return Path.Combine(Folder,"pending.tsv"); } }
    static string Hash(byte[] data) { return data==null?"-":PakFiles.Hash(data); }
    internal static string Entry(string file,byte[] before,byte[] after,string history)
    {
        return String.Join("\t",file,Hash(before),Hash(after),history);
    }

    internal static void Begin(IEnumerable<string> entries)
    {
        OfflinePack.Local(Folder);
        Directory.CreateDirectory(Folder);
        string tmp=Path.Combine(Folder,Guid.NewGuid().ToString("N")+".tmp");
        byte[] data=Encoding.UTF8.GetBytes(String.Join("\n",entries));
        using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        {
            f.Write(data,0,data.Length);
            f.Flush(true);
        }
        File.Move(tmp,Pending);
    }
    internal static void Finish()
    {
        File.Move(Pending,Path.Combine(Folder,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")+".tsv"));
    }
    internal static string[] Lines()
    {
        OfflinePack.Local(Pending);
        return File.ReadAllLines(Pending,Encoding.UTF8);
    }
    static string Current(string path)
    {
        OfflinePack.Local(path);
        PakFiles.Require(Directory.Exists(Path.GetDirectoryName(path)),"Missing directory. Reconnect the original storage.");
        return File.Exists(path)?Hash(OfflinePack.Load(path,131072)):"-";
    }
    internal static void Resolve(bool rollback)
    {
        var data=Lines().Select(s=>s.Split('\t')).ToArray();
        PakFiles.Require(data.Length>0,"Empty transaction record.");
        var undo=new List<string[]>();
        foreach(var row in data)
        {
            PakFiles.Require(row.Length==4,"Invalid transaction record.");
            string current=Current(row[0]);
            if(!rollback) {
                PakFiles.Require(current==row[2],"Save did not finish. Check "+row[0]);
                continue;
            }
            if(current==row[1]) continue;
            PakFiles.Require(current==row[2],"Unexpected changes. Preserve and inspect "+row[0]);
            if(row[1]!="-") PakFiles.Require(Current(row[3])==row[1],"Recovery copy missing or changed.");
            undo.Add(row);
        }
        foreach(var row in undo)
        {
            string target=row[0];
            PakFiles.Require(Current(target)==row[2],"Target changed while recovering.");
            if(row[1]=="-") {
                // Preserve a newly created file rather than deleting it.
                string moved=Path.Combine(Path.GetDirectoryName(row[3]),"interrupted-"+Guid.NewGuid().ToString("N")+".mpk");
                OfflinePack.Local(moved);
                File.Move(target,moved);
            } else {
                string tmp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
                OfflinePack.Save(tmp,OfflinePack.Load(row[3],131072));
                PakFiles.Require(Current(tmp)==row[1],"Recovery file changed.");
                File.Replace(tmp,target,null);
            }
            PakFiles.Require(Current(target)==row[1],"Recovery verification failed.");
        }
        Finish();
    }
    internal static void Prompt(Form owner)
    {
        if(!File.Exists(Pending)) return;
        using(var d=new Form {Text="Interrupted save",Width=850,Height=440,StartPosition=FormStartPosition.CenterParent})
        {
            var report=new TextBox {Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,
                Text="Review the affected files and recovery locations before continuing.\r\n\r\n"+
                    String.Join("\r\n",Lines().Select(s=>s.Replace("\t","\r\n   ")))};
            var bar=new FlowLayoutPanel { Dock=DockStyle.Bottom,Height=45 };
            d.Controls.Add(report);
            d.Controls.Add(bar);
            bar.Controls.Add(new Button {Text="Verify completed save",AutoSize=true,DialogResult=DialogResult.Yes});
            bar.Controls.Add(new Button {Text="Roll back interrupted save",AutoSize=true,DialogResult=DialogResult.No});
            bar.Controls.Add(new Button {Text="Close app",AutoSize=true,DialogResult=DialogResult.Cancel});
            var result=d.ShowDialog(owner);
            if(result==DialogResult.Yes) Resolve(false);
            else if(result==DialogResult.No && MessageBox.Show(owner,
                "Roll back this incomplete local save, including listed external files?",d.Text,MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes) Resolve(true);
        }
    }
}
