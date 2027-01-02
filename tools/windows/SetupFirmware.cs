using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

[assembly: System.Reflection.AssemblyTitle("CPAK2040 Pack Manager")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
#if CPAK_RC2
[assembly: System.Reflection.AssemblyInformationalVersion("1.0.0-rc2")]
#else
[assembly: System.Reflection.AssemblyInformationalVersion("1.0.0-rc.1")]
#endif

internal static class SetupFirmware
{
    internal const string Provision="977912EC126745008A03668F74CE635A55455CD8F767CD269CC5E6F3E00DBFF4";
#if CPAK_RC2
    internal const string Runtime="E6AEA355688203353E8C692DD50D23445CB95666E6011CCD970A5D2E2B9CE8D3";
    internal const string ReleaseLabel="1.0 RC2";
    internal const bool ExpandedRelease=true;
#else
    internal const string Runtime="9555EEE6989648DCFEA5CB8AD747EFB471AA5E9324DF830AB1A55DC80EE57612";
    internal const string ReleaseLabel="1.0 RC1";
    internal const bool ExpandedRelease=false;
#endif

    // Windows otherwise serves repeated reads from the same cached snapshot.
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr security,uint mode,uint flags,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool ReadFile(SafeFileHandle file,IntPtr data,int count,out int read,IntPtr overlapped);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern IntPtr VirtualAlloc(IntPtr address,UIntPtr size,uint type,uint protection);
    [DllImport("kernel32.dll")]
    static extern bool VirtualFree(IntPtr address,UIntPtr size,uint type);

    static byte[] ReadFlash(string root)
    {
        const uint noBuffering=0x20000000;
        using(var file=CreateFileW(Path.Combine(root,"FLASH.BIN"),0x80000000,7,IntPtr.Zero,3,noBuffering,IntPtr.Zero)) {
            if(file.IsInvalid) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            var bytes=new byte[CardSnapshot.FlashSize];
            // Unbuffered I/O needs a sector-aligned buffer. VirtualAlloc is page aligned.
            var buffer=VirtualAlloc(IntPtr.Zero,(UIntPtr)bytes.Length,0x3000,4);
            if(buffer==IntPtr.Zero) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            try {
                int count;
                if(!ReadFile(file,buffer,bytes.Length,out count,IntPtr.Zero))
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                PakFiles.Require(count==bytes.Length,"Incomplete flash read. Stop setup.");
                Marshal.Copy(buffer,bytes,0,count);
                return bytes;
            } finally { VirtualFree(buffer,UIntPtr.Zero,0x8000); }
        }
    }
    internal static void CheckReads(CardSnapshot card,Func<byte[]> read)
    {
        for(int pass=1;pass<=3;pass++)
            PakFiles.Require(card.Flash.SequenceEqual(read()),"Flash stability check failed on read "+pass+
                " of 3. Stop setup. Do not re-provision or write packs.");
    }
    internal static CardSnapshot StableCapture(string root)
    {
        var card=CardSnapshot.Capture();
        PakFiles.Require(card.Root==root && card.Unified && !card.PendingBatch && card.Selected==0,
            "Unexpected device, recovery state or selection. Stop and inspect in Manage device.");
        CheckReads(card,()=>ReadFlash(root));
        PakFiles.Require(Find(true)==root && card.Report.SequenceEqual(File.ReadAllBytes(Path.Combine(root,"DEVICE.BIN"))),
            "Device changed during verification. Stop setup.");
        return card;
    }

    internal static byte[] Image(bool runtime)
    {
        using(var stream=typeof(SetupFirmware).Assembly.GetManifestResourceStream(runtime?"runtime.uf2":"provision.uf2"))
        using(var memory=new MemoryStream()) {
            stream.CopyTo(memory);
            var bytes=memory.ToArray();
            Validate(bytes,runtime);
            return bytes;
        }
    }
    internal static void Validate(byte[] bytes,bool runtime)
    {
        int blocks=bytes.Length/512;
        int limit=runtime && ExpandedRelease?0x10000:0x40000;
        PakFiles.Require(blocks>0 && bytes.Length%512==0 && blocks<=limit/256,"Invalid UF2 size.");
        for(int i=0;i<blocks;i++) {
            Func<int,uint> word=n=>BitConverter.ToUInt32(bytes,i*512+n);
            PakFiles.Require(word(0)==0x0a324655 && word(4)==0x9e5d5157 && word(508)==0x0ab16f30 &&
                word(8)==0x2000 && word(12)==0x10000000+i*256 && word(16)==256 &&
                word(20)==i && word(24)==blocks && word(28)==0xe48bff56,"Unexpected RP2040 UF2 block or flash range.");
        }
        PakFiles.Require(PakFiles.Hash(bytes)==(runtime?Runtime:Provision),"Incorrect setup firmware. Stop installation.");
    }

    internal static bool IsBootInfo(string[] lines)
    {
        var ids=lines.Where(s=>s.StartsWith("Board-ID:",StringComparison.OrdinalIgnoreCase)).ToArray();
        return ids.Length==1 && ids[0].Substring(9).Trim()=="RPI-RP2";
    }
    internal static string Find(bool runtime)
    {
        var found=new List<string>();
        foreach(var drive in DriveInfo.GetDrives()) {
            if(drive.DriveType!=DriveType.Removable || !drive.IsReady) continue;
            string label=drive.VolumeLabel;
            if(label=="RPI-RP2") {
                PakFiles.Require(!runtime && IsBootInfo(File.ReadAllLines(Path.Combine(drive.Name,"INFO_UF2.TXT"))),
                    "Check the bootloader identity and disconnect any other Pico.");
                found.Add(drive.Name);
            } else if(label==PakFiles.UnifiedLabel || label==PakFiles.Label || label=="CPAK44READ") {
                PakFiles.Require(runtime && label==PakFiles.UnifiedLabel && PakFiles.CheckMaintenance(drive.Name),
                    "Disconnect other CPAK devices. Never provision a used Pico.");
                found.Add(drive.Name);
            }
        }
        return Single(found);
    }
    internal static string Single(List<string> roots)
    {
        PakFiles.Require(roots.Count<=1,"More than one device detected. Connect only one Pico.");
        return roots.SingleOrDefault();
    }
    internal static void Install(string expected,bool runtime)
    {
        Transfer(expected,runtime,()=>Find(false),(path,bytes)=>{
            using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.WriteThrough))
                output.Write(bytes,0,bytes.Length);
        });
    }
    internal static void Transfer(string expected,bool runtime,Func<string> detect,Action<string,byte[]> write)
    {
        byte[] bytes=Image(runtime);
        PakFiles.Require(!String.IsNullOrEmpty(expected) && detect()==expected,"Bootloader changed. Stop setup.");
        write(Path.Combine(expected,runtime?"RUNTIME.UF2":"SETUP.UF2"),bytes);
    }
}
