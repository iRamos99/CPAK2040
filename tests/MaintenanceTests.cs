using System;
using System.IO;
using System.Linq;
using System.Text;

internal static class MaintenanceTests
{
    static void Check(bool ok) { PakFiles.Require(ok,"Maintenance check failed."); }
    static void Reject(Action a)
    {
        try { a(); } catch(InvalidDataException) { return; }
        throw new Exception("Unsafe capture accepted.");
    }
    static void Put(byte[] b,int offset,uint value) { BitConverter.GetBytes(value).CopyTo(b,offset); }
    static void Seal(byte[] r,byte[] b)
    {
        Put(r,40,CardSnapshot.Crc(b,0,b.Length));
        Put(r,60,CardSnapshot.Crc(r,0,60));
    }
    internal static void Live(string before)
    {
        var card=CardSnapshot.Capture();
        Check(card.Differences(new Collection45(before)).Length==0);
        string folder=card.Save(Path.GetFullPath(".build"));
        var again=CardSnapshot.Capture();
        Check(again.Board==card.Board && again.Flash.SequenceEqual(card.Flash));
        Console.WriteLine("PASS physical device, read-only flag, CRC, 45 packs, repeated identity and selection "+PakFiles.Name(card.Selected));
        Console.WriteLine(folder);
    }
    internal static void Test()
    {
        var image=new byte[2097152];
        var report=new byte[64];
        Encoding.ASCII.GetBytes("CPAK44A1ABCDEFGH").CopyTo(report,0);
        uint[] fields={2097152,0x98000,32768,45,1,0,0,1};
        for(int i=0;i<fields.Length;i++) Put(report,16+i*4,fields[i]);
        foreach(int offset in new[]{0x95000,0x96000}) {
            Encoding.ASCII.GetBytes("LAY\x01").CopyTo(image,offset);
            Put(image,offset+4,1);
            for(int j=8;j<13;j++) image[offset+j]=255;
            Put(image,offset+252,CardSnapshot.Crc(image,offset,252));
        }
        Seal(report,image);
        var first=new CardSnapshot(report,image);
        string root=Path.Combine(Path.GetFullPath(".build"),"card-"+Guid.NewGuid().ToString("N"));
        var capture=new Collection45(first.Save(root));
        var project=Project.Create(Path.Combine(root,"test"),"Test",capture);
        Check(first.Differences(project).Length==0);
        Pairing.Bind(project.Project,first.Board,"First",true);
        var pair=Pairing.Load(project.Project);
        Check(Pairing.Previous(first.Board,root)!="");
        report[8]++;
        Seal(report,image);
        var second=new CardSnapshot(report,image);
        Reject(()=>Pairing.Bind(project.Project,second.Board,"Second",true));
        Reject(()=>second.Comparison(project,pair));
        report[8]--;
        image[0x98000]++;
        Reject(()=>new CardSnapshot(report,image));
        Seal(report,image);
        var changed=new CardSnapshot(report,image);
        Check(changed.Differences(project).Length==1 && changed.Comparison(project,pair)[1].Contains("Device changed"));
        var pull=changed.Pull(project,pair,new[]{0});
        Check(pull.Count==1 && pull[project.Files[0]].SequenceEqual(changed.Pack(0)) && !project.Files[0].Changed);
        Reject(()=>changed.Pull(project,pair,new[]{1}));
        project.Files[0].Locked=true;
        Reject(()=>changed.Pull(project,pair,new[]{0}));
        project.Files[0].Locked=false;
        project.Files[0].Current=PackFile.Format();
        SaveSession.Commit(project,project.Files,null);
        Check(changed.Comparison(project,pair)[1].Contains("Conflict"));
        Check(first.Comparison(project,pair)[1].Contains("Project changed"));
        for(int i=0;i<45;i++) image[0x98000+i*32768]++;
        Seal(report,image);
        Check(new CardSnapshot(report,image).Differences(project).Length==45);
        image[0x95004]=2;
        Put(image,0x950fc,CardSnapshot.Crc(image,0x95000,252));
        Seal(report,image);
        Reject(()=>new CardSnapshot(report,image));
        Array.Clear(report,8,8);
        Seal(report,image);
        Reject(()=>new CardSnapshot(report,image));
        Console.WriteLine("PASS card identities, pairing, stale layout, 0/1/45 differences, CRC and conflict classification");
    }
}
