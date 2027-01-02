using System;
using System.Linq;
using System.Text;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

internal sealed class BatchSender
{
    readonly byte[] plan=new byte[256];
    readonly byte[][] images;
    readonly byte[] crc;
    readonly ulong session;
    readonly bool[] changed=new bool[45];
    internal readonly bool Resume;
    internal readonly string Summary;
    internal readonly byte[] Board;
    static void Seal(byte[] bytes)
    {
        int n=bytes.Length-4;
        BitConverter.GetBytes(CardSnapshot.Crc(bytes,0,n)).CopyTo(bytes,n);
    }

    internal BatchSender(CardSnapshot card,Collection45 project,string folder)
    {
        var preview=new PushPreview(card,project,folder);
        var masks=CardSnapshot.ProjectMasks(project);
        images=CardSnapshot.ProjectUnits(project,masks);
        Board=card.Report.Skip(8).Take(8).ToArray();
        session=card.Session;
        crc=card.Report.Skip(40).Take(4).ToArray();
        byte[] pending=card.RecoveryPlan("CPB2") ?? card.RecoveryPlan("CPB1");
        bool layoutPlan=card.LayoutWrites && (pending==null || Encoding.ASCII.GetString(pending,0,4)=="CPB2");
        Encoding.ASCII.GetBytes(layoutPlan?"CPB2":"CPB1").CopyTo(plan,0);
        Board.CopyTo(plan,4);
        Encoding.ASCII.GetBytes(Encoding.ASCII.GetString(project.Project.Head).Substring(0,32)).CopyTo(plan,216);
        new Guid(project.Project.Id).ToByteArray().CopyTo(plan,12);
        plan[34]=(byte)card.Selected;
        plan[35]=1;
        bool changing=!masks.SequenceEqual(card.Masks);
        int selection=CardSnapshot.Span(masks,CardSnapshot.Owner(masks,card.Selected)).Item1;
        if(layoutPlan) {
            BitConverter.GetBytes(checked(card.Generation+(changing?1u:0u))).CopyTo(plan,216);
            BitConverter.GetBytes(card.Generation).CopyTo(plan,220);
            masks.CopyTo(plan,224);
            card.Masks.CopyTo(plan,229);
            plan[234]=(byte)selection;
        }
        Resume=card.PendingBatch;
        if(Resume) {
            PakFiles.Require(pending!=null,"No complete recovery record. Preserve the original backup.");
            Array.Copy(pending,28,plan,28,6);
        } else PakFiles.Require(!preview.Blocked && (preview.Count>0 || changing),"No eligible batch. Review Preview push first.");
        var names=new StringBuilder();
        for(int i=0;i<45;i++) {
            changed[i]=!images[i].SequenceEqual(card.Unit(i));
            int flag=1<<(i%8);
            if(changed[i]) {
                if(!Resume) plan[28+i/8]|=(byte)flag;
                int owner=CardSnapshot.Owner(masks,i);
                PakFiles.Require((plan[28+i/8]&flag)!=0 && !project.Files[owner].Locked,"Unexpected or locked pack.");
                names.AppendLine(PakFiles.Name(owner)+"    /    Unit "+(i%9+1));
            }
            BitConverter.GetBytes(CardSnapshot.Crc(images[i],0,32768)).CopyTo(plan,36+i*4);
        }
        Seal(plan);
        PakFiles.Require(!Resume || pending.SequenceEqual(plan),"Resume requires the original paired project and revision.");
        Summary=(Resume?"Resume interrupted batch":"Push saved revision")+"   "+project.Project.Name+"   "+
            Encoding.ASCII.GetString(project.Project.Head,0,8)+"\r\nBoard "+card.Board+"    Active "+card.ActiveName+
            " → "+PakFiles.Name(CardSnapshot.Owner(masks,card.Selected))+
            (changing?"\r\nFolder masks   "+PushPreview.Masks(card.Masks)+" → "+PushPreview.Masks(masks):"")+
            "\r\nRecovery copy   "+folder+"\r\n"+changed.Count(x=>x)+
            (layoutPlan?(changed.Count(x=>x)==1?" unit":" units"):(changed.Count(x=>x)==1?" pack":" packs"))+" to replace\r\n"+names;
    }

    internal void CheckHello(byte[] hello)
    {
        PakFiles.Require(hello.Length==64 && Encoding.ASCII.GetString(hello,0,4)=="HID1" &&
            (session==0 || session==BitConverter.ToUInt64(hello,8)) && hello[4]==(Resume?1:0) && hello.Skip(8).Take(8).Any(x=>x!=0) &&
            Board.SequenceEqual(hello.Skip(16).Take(8)) && crc.SequenceEqual(hello.Skip(24).Take(4)) &&
            BitConverter.ToUInt32(hello,60)==CardSnapshot.Crc(hello,0,60),"Wrong, stale or inactive HID session.");
    }

    internal void Send(byte[] hello,Func<byte[],byte[]> exchange,Action<int> progress)
    {
        CheckHello(hello);
        uint sequence=0;
        Func<byte,int,byte[],int> send=(op,index,data)=>{
            int next=0;
            for(int pos=0;pos<Math.Max(1,data.Length);pos+=44) {
                var frame=new byte[64];
                frame[0]=op;
                frame[1]=(byte)index;
                frame[2]=(byte)Math.Min(44,data.Length-pos);
                BitConverter.GetBytes(sequence++).CopyTo(frame,4);
                Array.Copy(hello,8,frame,8,8);
                Array.Copy(data,pos,frame,16,frame[2]);
                Seal(frame);
                var reply=exchange(frame);
                PakFiles.Require(reply.Length==64 && reply[0]==op &&
                    reply.Skip(4).Take(12).SequenceEqual(frame.Skip(4).Take(12)) &&
                    BitConverter.ToUInt32(reply,60)==CardSnapshot.Crc(reply,0,60),
                    "Rejected or stale response. Reconnect and capture before continuing.");
                next=reply[1];
            }
            return next;
        };
        send(1,0,plan);
        int target=send(2,0,crc);
        for(int i=0;i<45;i++) if(changed[i]) {
            PakFiles.Require(target==i,"Unexpected target.");
            progress(i);
            send(3,i,images[i]);
            target=send(4,i,new byte[0]);
        }
        PakFiles.Require(target==45 && send(5,0,new byte[0])==45,"Incomplete batch.");
    }
}

internal sealed class BatchHid : IDisposable
{
    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_List_SizeW(out uint count,ref Guid guid,string device,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_ListW(ref Guid guid,string device,[Out] char[] paths,uint count,uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
    static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr security,uint disposition,uint flags,IntPtr template);
    [DllImport("hid.dll")][return:MarshalAs(UnmanagedType.U1)]
    static extern bool HidD_GetFeature(SafeFileHandle h,[In,Out] byte[] data,int n);
    [DllImport("hid.dll")][return:MarshalAs(UnmanagedType.U1)]
    static extern bool HidD_SetFeature(SafeFileHandle h,byte[] data,int n);
    readonly SafeFileHandle handle;
    internal BatchHid()
    {
        Guid guid;
        HidD_GetHidGuid(out guid);
        uint n;
        PakFiles.Require(CM_Get_Device_Interface_List_SizeW(out n,ref guid,null,0)==0,"Cannot enumerate HID.");
        var paths=new char[n];
        PakFiles.Require(CM_Get_Device_Interface_ListW(ref guid,null,paths,n,0)==0,"HID list changed.");
        var found=new string(paths).Split('\0').Where(s=>s.StartsWith(@"\\?\hid#vid_cafe&pid_4006&mi_01#",StringComparison.OrdinalIgnoreCase)).ToArray();
        PakFiles.Require(found.Length==1,"Connect one 4.4B maintenance Pico. Earlier firmware supports preview only.");
        handle=CreateFileW(found[0],0xc0000000,3,IntPtr.Zero,3,0,IntPtr.Zero);
        PakFiles.Require(!handle.IsInvalid,"Cannot open maintenance HID.");
    }
    internal byte[] Read()
    {
        var buffer=new byte[65];
        PakFiles.Require(HidD_GetFeature(handle,buffer,65),"Cannot read HID response.");
        return buffer.Skip(1).ToArray();
    }
    internal byte[] Exchange(byte[] frame)
    {
        var buffer=new byte[65];
        frame.CopyTo(buffer,1);
        PakFiles.Require(HidD_SetFeature(handle,buffer,65),"Transfer interrupted. Reconnect and capture.");
        return Read();
    }
    public void Dispose() { handle.Dispose(); }
}
