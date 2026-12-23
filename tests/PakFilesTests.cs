using System;
using System.IO;
using System.Linq;

internal static class PakFilesTests
{
    static void Reject(Action action)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        catch (FileNotFoundException) { return; }
        throw new Exception("Unsafe operation accepted.");
    }

    static void Main(string[] args)
    {
        if (args.Length == 1)
        {
            // Optional live check is read-only even on a real restore drive.
            int bank = PakFiles.Identify(args[0]);
            string name = bank == -1 ? PakFiles.Name(0) : "MEMPAK.MPK";
            using (FileStream f = File.OpenRead(Path.Combine(args[0], name)))
                PakFiles.CheckHandle(f, bank);
            Console.WriteLine("PASS physical drive identity and open handle, mode/index " + bank);
            return;
        }

        string temp = Path.Combine(Path.GetTempPath(), "CPAK-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
#if CPAK_V02
            const int count = 45;
            const uint serial = 0x4500;
            if (PakFiles.Decode(0x2045) != -1) throw new Exception();
            Reject(() => PakFiles.Decode(0x2040));
            Reject(() => PakFiles.Decode(0x4000));
            Reject(() => PakFiles.Decode(0x4027));
#else
            const int count = 40;
            const uint serial = 0x4000;
            if (PakFiles.Decode(0x2040) != -1) throw new Exception();
            Reject(() => PakFiles.Decode(0x2045));
            Reject(() => PakFiles.Decode(0x4500));
#endif
            var images = Enumerable.Range(0, count).Select(i => Enumerable.Repeat((byte)i, 32768).ToArray()).ToArray();
            string folder = PakFiles.Save(temp, "test", 0, count, i => images[i]);
            string[] manifest = File.ReadAllLines(Path.Combine(folder,"SHA256SUMS.txt"));
            if (manifest.Length != count) throw new Exception();
#if CPAK_V02
            string layout = File.ReadAllText(Path.Combine(folder,"LAYOUT.txt"));
            if (!layout.Contains("Masks=FF,FF,FF,FF,FF") || !layout.Contains("Files=45")) throw new Exception();
#endif
            Reject(() => PakFiles.Decode(serial + count));
            Reject(() => PakFiles.Name(count));
            Reject(() => PakFiles.Decode(0x3fff));
            string path = Path.Combine(temp, "MEMPAK.MPK");
            Action<FileStream,int> simulated = (f, i) => {};
            Reject(() => PakFiles.Restore(temp, 0, images[0], images[1], folder, simulated));
            for (int i = 0; i < count; ++i)
            {
                int per = count / 5;
                if (PakFiles.Decode(serial+(uint)i) != i ||
                    PakFiles.Name(i) != String.Format("F{0:00}P{1:00}.MPK", i/per+1, i%per+1) ||
                    manifest[i] != PakFiles.Hash(images[i]) + "  " + PakFiles.Name(i)) throw new Exception();
                byte[] original = images[i], next = images[(i+1)%count];
                File.WriteAllBytes(path, original);
                Reject(() => PakFiles.Restore(temp, i, original, original, folder, simulated));
                Reject(() => PakFiles.Restore(temp, i, original, new byte[32767], folder, simulated));
                Reject(() => PakFiles.Restore(temp, i, original, new byte[32769], folder, simulated));
                Reject(() => PakFiles.Restore(temp, i, original, next, folder,
                    (f, n) => { throw new InvalidDataException("Changed volume"); }));
                Reject(() => PakFiles.Restore(temp, i, next, original, folder, simulated));
                if (!PakFiles.Read(path).SequenceEqual(original)) throw new Exception();
                PakFiles.Restore(temp, i, original, next, folder, simulated);
                if (!PakFiles.Read(path).SequenceEqual(next)) throw new Exception();
                Reject(() => PakFiles.Restore(temp, i, original, next, folder, simulated));
            }
            Console.WriteLine("PASS " + count + " backups and simulated restores, invalid files, stale targets and identity checks");
        }
        finally { Directory.Delete(temp, true); }
    }
}
