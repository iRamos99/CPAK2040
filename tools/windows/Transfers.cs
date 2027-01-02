using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

internal sealed partial class Desk
{
    static PakNote[] Selection(Side side)
    {
        var notes=side.Notes.SelectedItems.Cast<ListViewItem>().Select(row=>(PakNote)row.Tag).ToArray();
        PakFiles.Require(notes.Length!=0,"Select one or more notes first.");
        return notes;
    }
    static DialogResult Duplicate(PakNote note)
    {
        return MessageBox.Show("A note with the same identity exists for "+note.Title+
            ".\r\n\r\nYes   Replace destination note\r\nNo   Skip this note\r\nCancel   Cancel entire transfer",
            "Duplicate note",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button3);
    }
    // Build all candidate bytes before updating either pane. References are
    // immutable snapshots. Move removes only notes actually accepted.
    internal static Dictionary<PackFile,byte[]> Simulate(Side from,Side to,PakNote[] notes,
        bool move,Func<PakNote,DialogResult> duplicate,bool formatErased=false)
    {
        var edits=new Dictionary<PackFile,byte[]>();
        OfflinePack dest;
        if(formatErased) {
            PakFiles.Require(to.File.Describe(to.Index,out dest)=="Erased","Only unformatted packs can be initialized during transfer.");
            dest=new OfflinePack(to.File.Name,PackFile.Format());
        } else dest=to.File.Read(to.Index);
        var src=move ? from.File.Read(from.Index) : null;
        foreach(var n in notes)
        {
            var old=dest.Notes.FirstOrDefault(x=>x.Key==n.Key);
            if(old!=null)
            {
                var result=duplicate(n);
                if(result==DialogResult.No) continue;
                if(result!=DialogResult.Yes) return new Dictionary<PackFile,byte[]>();
                dest=new OfflinePack(dest.Name,dest.Remove(old));
            }
            byte[] next=dest.Insert(n);
            dest=new OfflinePack(dest.Name,next);
            edits[to.File]=to.File.Replace(to.Index,next,to.File.Current);
            if(move)
            {
                var original=src.Notes.Single(x=>x.Key==n.Key);
                PakFiles.Require(original.Data.SequenceEqual(n.Data),"Selection changed.");
                byte[] remaining=src.Remove(n);
                src=new OfflinePack(src.Name,remaining);
                edits[from.File]=from.File.Replace(from.Index,remaining,from.File.Current);
            }
        }
        return edits;
    }
    void Transfer(Side from,Side to,bool move)
    {
        TransferNotes(from,to,Selection(from),move);
    }
    void TransferNotes(Side from,Side to,PakNote[] notes,bool move)
    {
        Writable(to);
        if(move) Writable(from);
        OfflinePack pack;
        bool format=to.File.Describe(to.Index,out pack)=="Erased";
        if(format && !Confirm("Format "+to.File.Name+" and "+(move?"move":"copy")+" "+notes.Length+
            " note(s) into it? Both changes will be staged together.")) return;
        if(!format && pack==null) throw new InvalidDataException("This pack needs review. Back it up before formatting it manually.");
        if(move && !format && !Confirm("Move "+notes.Length+" selected note(s) from "+from.File.Name+" to "+to.File.Name+"?")) return;
        Apply(Simulate(from,to,notes,move,Duplicate,format));
    }
    void DeleteNotes(Side side)
    {
        DeleteSelected(side,Selection(side));
    }
    void DeleteSelected(Side side,PakNote[] selected)
    {
        Writable(side);
        if(!Confirm("Delete "+selected.Length+" note(s) from "+side.File.Name+" when saved?")) return;
        var p=side.File.Read(side.Index);
        byte[] data=null;
        foreach(var n in selected) { data=p.Remove(n); p=new OfflinePack(p.Name,data); }
        Stage(side.File,side.File.Replace(side.Index,data,side.File.Current));
    }
    void ImportNote(Side side)
    {
        Writable(side);
        using(var open=new OpenFileDialog {Filter="CPAK note|*.cpnote",Multiselect=true})
            if(open.ShowDialog()==DialogResult.OK)
                TransferNotes(null,side,open.FileNames.Select(path=>PakNote.DecodeFile(OfflinePack.Load(path,131072))).ToArray(),false);
    }
    void ToggleLock(Side side)
    {
        PakFiles.Require(side.File!=null,"Select a pack.");
        if(side.File.ProjectMember)
        {
            PakFiles.Require(!side.File.ContentChanged || side.File.Locked,"Save changes before locking this pack.");
            Apply(new Dictionary<PackFile,byte[]>(),new Dictionary<PackFile,bool>{{side.File,!side.File.Locked}});
        }
        else side.File.Locked=!side.File.Locked;
        RefreshAll();
    }
    void NoteDetails(PakNote n)
    {
        MessageBox.Show(this,n.Title+"\r\nGame and company   "+n.Game+"\r\nSlot "+n.Slot+
            "    "+n.Pages+" pages    "+n.Data.Length+" bytes\r\nFirst page "+n.Entry[7]+
            "\r\nSHA-256\r\n"+PakFiles.Hash(n.Data),"Note properties");
    }
    Side dragging;
    partial void Transfers()
    {
        foreach(var pane in new[]{LeftPane,RightPane})
        {
            Side side=pane, other=pane==LeftPane?RightPane:LeftPane;
            Add(side.Buttons,"Export note",delegate {
                var sel=Selection(side);
                PakFiles.Require(sel.Length==1,"Select one note to export.");
                Export(side.File.Name+"-slot"+sel[0].Slot+".cpnote",sel[0].Encode());
            });
            Add(side.Buttons,"Import",delegate { ImportNote(side); });
            Add(side.Buttons,side==LeftPane?"Copy →":"← Copy",delegate { Transfer(side,other,false); });
            Add(side.Buttons,side==LeftPane?"Move →":"← Move",delegate { Transfer(side,other,true); });
            Add(side.Buttons,"Delete",delegate { DeleteNotes(side); });
            Add(side==LeftPane ? layoutTools : browserTools,"Lock / unlock",delegate { ToggleLock(side); });
            side.Notes.DoubleClick+=delegate { Run(delegate { NoteDetails(Selection(side)[0]); }); };
            side.Notes.KeyDown+=delegate(object sender,KeyEventArgs e) {
                if(e.KeyCode==Keys.Delete) Run(delegate { DeleteNotes(side); });
            };
            side.Notes.AllowDrop=true;
            side.Notes.ItemDrag+=delegate { dragging=side;
                try { side.Notes.DoDragDrop("CPAK note",DragDropEffects.Copy|DragDropEffects.Move); }
                finally { dragging=null; } };
            DragEventHandler over=delegate(object sender,DragEventArgs e) {
                e.Effect=dragging==other ?
                    ((e.KeyState&4)!=0 ? DragDropEffects.Move : DragDropEffects.Copy) : DragDropEffects.None;
            };
            side.Notes.DragEnter+=over;
            side.Notes.DragOver+=over;
            side.Notes.DragDrop+=delegate(object sender,DragEventArgs e) {
                over(sender,e);
                if(e.Effect!=DragDropEffects.None) Run(delegate { Transfer(other,side,e.Effect==DragDropEffects.Move); });
            };
        }
    }
}
