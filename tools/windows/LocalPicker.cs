using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Shell common item dialog. Preserve native path entry, navigation and
// cancellation while adding an explicit action for the folder in view.
[ComVisible(true), InterfaceType(ComInterfaceType.InterfaceIsIUnknown),
 Guid("973510DB-7D7F-452B-8975-74A85828D354")]
public interface IDeskDialogEvents
{
    void OnFileOk(IntPtr d);
    void OnFolderChanging(IntPtr d,IntPtr folder);
    void OnFolderChange(IntPtr d);
    void OnSelectionChange(IntPtr d);
    void OnShareViolation(IntPtr d,IntPtr item,out int response);
    void OnTypeChange(IntPtr d);
    void OnOverwrite(IntPtr d,IntPtr item,out int response);
}

[ComVisible(true), InterfaceType(ComInterfaceType.InterfaceIsIUnknown),
 Guid("36116642-D713-4B97-9B83-7484A9D00433")]
public interface IDeskControls
{
    void OnItemSelected(IntPtr d,uint id,uint item);
    void OnButtonClicked(IntPtr d,uint id);
    void OnCheckButtonToggled(IntPtr d,uint id,int check);
    void OnControlActivating(IntPtr d,uint id);
}

[ComVisible(true),ClassInterface(ClassInterfaceType.None)]
public sealed class LocalPicker : IDeskDialogEvents, IDeskControls
{
    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Item
    {
        void BindToHandler(); void GetParent();
        void GetDisplayName(uint kind,[MarshalAs(UnmanagedType.LPWStr)] out string name);
    }
    [ComImport, Guid("E6FDD21A-163F-4975-9C8C-A69F1BA37034"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Customize
    {
        void EnableOpenDropDown(); void AddMenu();
        void AddPushButton(uint id,[MarshalAs(UnmanagedType.LPWStr)] string text);
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Filter { public string Label, Pattern; }

    [ComImport, Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Dialog
    {
        [PreserveSig] int Show(IntPtr owner);
        void SetFileTypes(uint count,ref Filter filter);
        void SetFileTypeIndex(); void GetFileTypeIndex();
        void Advise(IDeskDialogEvents sink,out uint cookie);
        void Unadvise(uint cookie);
        void SetOptions(uint flags); void GetOptions(out uint flags);
        void SetDefaultFolder(); void SetFolder(Item folder); void GetFolder(out Item folder);
        void GetCurrentSelection(); void SetFileName(); void GetFileName();
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string text);
        void SetOkButtonLabel(); void SetFileNameLabel(); void GetResult(out Item result);
        void AddPlace(); void SetDefaultExtension(); void Close(int result);
        void SetClientGuid(ref Guid id);
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
    static extern void SHCreateItemFromParsingName(string path,IntPtr context,ref Guid iid,out Item item);

    Dialog dialog;
    string chosen;
    static string FilePath(Item item)
    {
        try {
            string name;
            item.GetDisplayName(0x80058000,out name); // SIGDN_FILESYSPATH
            return name;
        } finally { Marshal.ReleaseComObject(item); }
    }
    internal string Pick(IntPtr owner,string current,bool initializeOnly=false)
    {
        dialog=(Dialog)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")));
        try {
            Guid client=new Guid("BD1DB46E-44E1-4A25-B246-A9CCB96FC050");
            dialog.SetClientGuid(ref client);
            uint options;
            dialog.GetOptions(out options);
            dialog.SetOptions(options|0x40|0x800|0x1000); // filesystem, existing path and file
            dialog.SetTitle("Open a local MPK or use the current folder");
            var filter=new Filter {Label="Controller Pak",Pattern="*.mpk"};
            dialog.SetFileTypes(1,ref filter);
            if(Directory.Exists(current)) {
                Guid iid=typeof(Item).GUID;
                Item item;
                SHCreateItemFromParsingName(current,IntPtr.Zero,ref iid,out item);
                try { dialog.SetFolder(item); } finally { Marshal.ReleaseComObject(item); }
            }
            ((Customize)dialog).AddPushButton(101,"Use this folder");
            uint cookie;
            dialog.Advise(this,out cookie);
            try {
                if(initializeOnly) return null;
                int hr=dialog.Show(owner);
                if(hr==unchecked((int)0x800704C7)) return null;
                Marshal.ThrowExceptionForHR(hr);
                if(chosen!=null) return chosen;
                Item result;
                dialog.GetResult(out result);
                return FilePath(result);
            } finally { dialog.Unadvise(cookie); }
        } finally { Marshal.FinalReleaseComObject(dialog); }
    }
    public void OnButtonClicked(IntPtr d,uint id)
    {
        if(id!=101) return;
        try {
            Item item;
            dialog.GetFolder(out item);
            chosen=FilePath(item);
            dialog.Close(0);
        } catch(COMException) {
            chosen=null;
            MessageBox.Show("Navigate to a folder on a local disk first.");
        }
    }
    public void OnFileOk(IntPtr d) {}
    public void OnFolderChanging(IntPtr d,IntPtr folder) {}
    public void OnFolderChange(IntPtr d) {}
    public void OnSelectionChange(IntPtr d) {}
    public void OnShareViolation(IntPtr d,IntPtr item,out int response) { response=0; }
    public void OnTypeChange(IntPtr d) {}
    public void OnOverwrite(IntPtr d,IntPtr item,out int response) { response=0; }
    public void OnItemSelected(IntPtr d,uint id,uint item) {}
    public void OnCheckButtonToggled(IntPtr d,uint id,int check) {}
    public void OnControlActivating(IntPtr d,uint id) {}
}
