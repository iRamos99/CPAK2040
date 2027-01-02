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
    static void LayoutRecord(byte[] image,int offset,uint generation,byte[] masks,int? selected=null)
    {
        var page=Enumerable.Repeat((byte)255,256).ToArray();
        Encoding.ASCII.GetBytes(selected.HasValue?"SEL\x01":"LAY\x01").CopyTo(page,0);
        Put(page,4,generation);
        masks.CopyTo(page,8);
        if(selected.HasValue) page[13]=(byte)selected.Value;
        Put(page,252,CardSnapshot.Crc(page,0,252));
        page.CopyTo(image,offset);
    }

    static void TestLayoutPush(string root,byte[] template,Collection45 standard)
    {
        var image=(byte[])template.Clone();
        var masks=CardSnapshot.ProjectMasks(standard);
        for(int i=0;i<45;i++) standard.Files[i].Current.CopyTo(image,CardSnapshot.Start+i*32768);
        LayoutRecord(image,0x95000,1,masks);
        LayoutRecord(image,0x96000,1,masks);
        LayoutRecord(image,0x97000,1,masks,2);
        var report=new byte[64];
        Encoding.ASCII.GetBytes("CPAK46U1LAYTEST1").CopyTo(report,0);
        uint[] fields={2097152,0x98000,32768,45,1,2,0,15};
        for(int i=0;i<fields.Length;i++) Put(report,16+i*4,fields[i]);
        report[48]=1;
        Seal(report,image);
        var before=new CardSnapshot(report,image);
        string capture=before.Save(root);
        var project=Project.Create(Path.Combine(root,"layout-usb"),"USB layout",new Collection45(capture));
        Pairing.Bind(project.Project,before.Board,"USB layout fixture",true);
        var initial=project.Project.Head;
        for(int folder=0;folder<2;folder++) {
            var layout=new OfflineLayout(project.Files.Skip(folder*9).Take(9).ToArray());
            layout.Merge(0);
            if(folder==0) layout.Merge(0);
            foreach(var edit in layout.Edits()) edit.Key.Current=edit.Value;
        }
        SaveSession.Commit(project,project.Files,null);
        project=new Collection45(project.Folder);
        Check(project.Trusted && project.Expanded);
        var preview=new PushPreview(before,project,capture);
        Check(preview.LayoutChange && !preview.Blocked && preview.Run(before,project).Contains("Simulation passed"));
        var sender=new BatchSender(before,project,capture);
        var hello=new byte[64];
        Encoding.ASCII.GetBytes("HID1").CopyTo(hello,0);
        hello[8]=1;
        Array.Copy(report,8,hello,16,8);
        Array.Copy(report,40,hello,24,4);
        Put(hello,60,CardSnapshot.Crc(hello,0,60));
        var target=CardSnapshot.ProjectMasks(project);
        Check(target[0]==0xf9 && target[1]==0xfd);
        var units=CardSnapshot.ProjectUnits(project,target);
        var changed=Enumerable.Range(0,45).Where(i=>!units[i].SequenceEqual(before.Unit(i))).ToArray();
        byte[] plan=new byte[256];
        int pos=0;
        using(var stream=File.Create(".build/batch-layout.frames")) {
            stream.Write(image,0,image.Length);
            sender.Send(hello,frame=>{
                stream.Write(frame,0,64);
                if(frame[0]==1) {
                    Array.Copy(frame,16,plan,pos,frame[2]);
                    pos+=frame[2];
                }
                var ack=(byte[])frame.Clone();
                ack[1]=(byte)(frame[0]==5?45:changed.FirstOrDefault(i=>i>frame[1]));
                if(frame[0]==2) ack[1]=(byte)changed[0];
                if(frame[0]==4 && frame[1]==changed.Last()) ack[1]=45;
                Put(ack,60,CardSnapshot.Crc(ack,0,60));
                return ack;
            },i=>{});
            foreach(var unit in units) stream.Write(unit,0,unit.Length);
        }
        var result=(byte[])image.Clone();
        for(int i=0;i<45;i++) units[i].CopyTo(result,CardSnapshot.Start+i*32768);
        LayoutRecord(result,0x95000,2,target);
        LayoutRecord(result,0x96000,2,target);
        LayoutRecord(result,0x97000,2,target,0);
        var pending=(byte[])result.Clone();
        plan.CopyTo(pending,0x94000);
        var pendingReport=(byte[])report.Clone();
        pendingReport[48]=2;
        Seal(pendingReport,pending);
        var recovery=new CardSnapshot(pendingReport,pending);
        Check(new BatchSender(recovery,project,recovery.Save(root)).Resume);
        Put(report,32,2);
        Put(report,36,0);
        report[48]=3;
        Seal(report,result);
        var after=new CardSnapshot(report,result);
        before.CheckReconnect(after,project);
        var expandedCapture=new Collection45(after.Save(root));
        Check(expandedCapture.Trusted && after.Differences(expandedCapture).Length==0);
        Check(Project.Create(Path.Combine(root,"layout-captured"),"Captured",expandedCapture).Trusted);
        Pairing.Bind(project.Project,after.Board,"USB layout fixture",true);
        var original=project.Project.Read(initial).Snapshot;
        foreach(var file in project.Files.Select((f,i)=>new {File=f,Index=i}))
            file.File.Current=original.Files[file.Index].Current;
        SaveSession.Commit(project,project.Files,null);
        var restored=new Collection45(project.Folder);
        Check(!restored.Expanded && !new PushPreview(after,restored,after.Save(root)).Blocked);
        result[CardSnapshot.Start+32768]^=1;
        Seal(report,result);
        var drift=new CardSnapshot(report,result);
        Check(drift.Changes(restored,Pairing.Load(restored.Project)).Values.All(x=>x==CardSnapshot.Difference.Conflict));
        Console.WriteLine("PASS 64/96 KiB layout push, recovery capture, logical readback, conflict guard and saved layout rollback");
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
    static void TestUnified(CardSnapshot original,Collection45 saved,string root)
    {
        var report=(byte[])original.Report.Clone();
        Encoding.ASCII.GetBytes("CPAK46U1").CopyTo(report,0);
        Put(report,44,7);
        Seal(report,original.Flash);
        Reject(()=>new CardSnapshot(report,original.Flash));
        report[48]=8;
        Seal(report,original.Flash);
        var before=new CardSnapshot(report,original.Flash);
        Reject(()=>Unified.EjectId(original));
        Check(Unified.EjectId(before)==@"USB\VID_CAFE&PID_4006\CPAK"+before.Board+"U");
        var pendingFlash=(byte[])before.Flash.Clone();
        pendingFlash[0x93000]=0;
        var pendingReport=(byte[])report.Clone();
        Seal(pendingReport,pendingFlash);
        var pendingCard=new CardSnapshot(pendingReport,pendingFlash);
        Reject(()=>Unified.EjectId(pendingCard));
        Unified.CheckEject(0,0,"");
        try { Unified.CheckEject(0x17,5,"Explorer"); Check(false); }
        catch(Unified.EjectFailure ex) { Check(ex.Details.Contains("Explorer") && !ex.Message.Contains("Explorer") && ex.Message.Contains("Close")); }
        try { Unified.CheckEject(0x17,6,@"STORAGE\Volume"); Check(false); }
        catch(Unified.EjectFailure ex) { Check(ex.Message.Contains("in use") && !ex.Message.Contains("STORAGE") && ex.Details.Contains("veto 6")); }
        try { Unified.CheckEject(0x33,0,""); Check(false); }
        catch(IOException ex) { Check(ex.Message.Contains("Keep it connected")); }
        before.VerifyViews(before.Pack);
        Reject(()=>before.VerifyViews(i=>i==44?new byte[0]:before.Pack(i)));
        Check(before.Differences(saved).SequenceEqual(new[]{saved.Files[0].Name}));
        saved.Files[0].Locked=true;
        Reject(()=>new BatchSender(before,saved,before.Save(root)));
        saved.Files[0].Locked=false;
        var sender=new BatchSender(before,saved,before.Save(root));
        byte[] hello=new byte[64];
        Encoding.ASCII.GetBytes("HID1").CopyTo(hello,0);
        before.Report.Skip(48).Take(8).ToArray().CopyTo(hello,8);
        sender.Board.CopyTo(hello,16);
        Array.Copy(report,40,hello,24,4);
        Put(hello,60,CardSnapshot.Crc(hello,0,60));
        sender.CheckHello(hello);
        before.CheckSession(hello);
        hello[8]++;
        Put(hello,60,CardSnapshot.Crc(hello,0,60));
        Reject(()=>sender.CheckHello(hello));
        Reject(()=>before.CheckSession(hello));
        var image=(byte[])before.Flash.Clone();
        saved.Files[0].Current.CopyTo(image,CardSnapshot.Start);
        Seal(report,image);
        Reject(()=>before.CheckReconnect(new CardSnapshot(report,image),saved));
        report[48]++;
        Seal(report,image);
        var next=new CardSnapshot(report,image);
        before.CheckReconnect(next,saved);
        next.VerifyViews(i=>saved.Files[i].Current);
        report[8]++;
        Seal(report,image);
        Reject(()=>before.CheckReconnect(new CardSnapshot(report,image),saved));
        report[8]--;
        foreach(int at in new[]{0x93000,0x97000,0x01000,0x1fffff}) {
            image[at]++;
            Seal(report,image);
            Reject(()=>before.CheckReconnect(new CardSnapshot(report,image),saved));
            image[at]--;
        }
        image[0x1fffff]++;
        image[CardSnapshot.Start]++;
        Seal(report,image);
        Check(new CardSnapshot(report,image).Differences(saved).Length==2);
        Console.WriteLine("PASS unified reports, 45 file views, single target isolation and stale/changed readback rejection");
    }

    internal static void Test()
    {
        var image=new byte[2097152];
        for(int i=0x8b000;i<0x95000;i++) image[i]=255;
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
        Check(new PushPreview(first,project,capture.Folder).Run(first,project).Contains("identical"));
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
        string changedFolder=changed.Save(root);
        Check(new PushPreview(changed,project,changedFolder).Blocked);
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
        project=new Collection45(project.Folder);
        TestUnified(first,project,root);
        Check(new PushPreview(changed,project,changedFolder).Blocked);
        var preview=new PushPreview(first,project,capture.Folder);
        Check(preview.Count==1 && preview.Run(first,project).Contains("Simulation passed"));
        Reject(()=>preview.Run(changed,project));
        Reject(()=>preview.Run(second,project));
        Reject(()=>preview.Begin().Stage(1,project.Files[0].Current));
        Reject(()=>preview.Begin().Stage(0,new byte[32]));
        Reject(()=>preview.Begin().Stage(0,first.Pack(0)));
        Reject(()=>preview.Begin().Verify());
        foreach(string step in new[]{"erase","program","verify"}) {
            var interrupted=preview.Begin();
            Reject(()=>interrupted.Stage(0,project.Files[0].Current,(phase,bytes)=>{
                if(phase==step) throw new InvalidDataException("Interrupted");
            }));
            Reject(()=>interrupted.Verify());
            Reject(()=>interrupted.Stage(0,project.Files[0].Current));
        }
        Reject(()=>preview.Begin().Stage(0,project.Files[0].Current,(phase,bytes)=>{
            if(phase=="verify") bytes[CardSnapshot.Start]++;
        }));
        var drift=preview.Begin();
        drift.Stage(0,project.Files[0].Current,(phase,bytes)=>{
            if(phase=="verify") bytes[bytes.Length-1]++;
        });
        Reject(()=>drift.Verify());
        var done=preview.Begin();
        done.Stage(0,project.Files[0].Current);
        Reject(()=>done.Stage(0,project.Files[0].Current));
        done.Verify();
        Reject(()=>done.Verify());
        for(int i=1;i<45;i++) project.Files[i].Current=PackFile.Format();
        SaveSession.Commit(project,project.Files,null);
        project=new Collection45(project.Folder);
        Reject(()=>preview.Run(first,project));
        var sender=new BatchSender(first,project,capture.Folder);
        byte[] pending=(byte[])first.Flash.Clone();
        int pos=0;

        var hello=new byte[64];
        Encoding.ASCII.GetBytes("HID1").CopyTo(hello,0);
        hello[8]=1;
        Array.Copy(first.Report,8,hello,16,8);
        Array.Copy(first.Report,40,hello,24,4);
        Put(hello,60,CardSnapshot.Crc(hello,0,60));
        Reject(()=>sender.Send(hello,frame=>new byte[64],i=>{}));
        using(var stream=File.Create(".build/batch.frames")) {
            stream.Write(first.Flash,0,first.Flash.Length);
            sender.Send(hello,frame=>{
                stream.Write(frame,0,64);
                if(frame[0]==1) {
                    Array.Copy(frame,16,pending,0x94000+pos,frame[2]);
                    pos+=frame[2];
                }
                var ack=(byte[])frame.Clone();
                ack[1]=(byte)(frame[0]==4?frame[1]+1:frame[0]==5?45:0);
                Put(ack,60,CardSnapshot.Crc(ack,0,60));
                return ack;
            },i=>{});
            foreach(var file in project.Files) stream.Write(file.Current,0,file.Current.Length);
        }
        project.Files[0].Current.CopyTo(pending,CardSnapshot.Start);
        pending[CardSnapshot.Start+32768]=77;
        var interruptedReport=(byte[])first.Report.Clone();
        Seal(interruptedReport,pending);
        var partial=new CardSnapshot(interruptedReport,pending);
        var resume=new BatchSender(partial,project,partial.Save(root));
        Check(resume.Resume && resume.Summary.Contains("44 packs to replace"));
        Reject(()=>resume.CheckHello(hello));
        var full=new PushPreview(first,project,capture.Folder);
        Check(full.Count==45 && full.Run(first,project).Contains("Simulation passed"));
        Check(first.Differences(new Collection45(capture.Folder)).Length==0 && Pairing.Load(project.Project).Verified==pair.Verified);
        Console.WriteLine("PASS simulated 0/1/45, stale project, drift, conflicts, interruptions and duplicate commands");
        TestLayoutPush(root,first.Flash,project);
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
