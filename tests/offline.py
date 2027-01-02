"""Independent standard-pack vectors, offline CLI and placement tests."""
from contextlib import redirect_stdout
from io import StringIO
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0, str(Path("tools").resolve()))
from mpk import Note, insert, parse
from pak_offline import main, plan, title


def cli(args):
    return main(list(map(str, args)))


def blank():
    # Fixed single-bank ID vector from the libdragon formatter. Empty
    # allocation checksum is 123 * 3 modulo 256. No production writer used.
    image = bytearray(32768)
    block = bytes.fromhex("ffffffff051a5f13 0000000000000000 ffffffffffffffff ffff01ff662599cd")
    for pos in (32, 96, 128, 192):
        image[pos:pos+32] = block
    table = bytes.fromhex("0071") + bytes(8) + b"\0\3"*123
    image[256:768] = table*2
    return image


def entry(index, page=5):
    return b"NZZE01" + bytes([0, page, 2, 3, 0, 0, 26, 0, 0, 0, 26, 27, 28, 16+index]) + bytes(12)


def vector():
    # Slot 3: page 9 -> 5 -> 127 -> end. Checksum 113-9+5+127+1 = 237.
    image = blank()
    image[832:864] = entry(0, 9)
    for pos in (256, 512):
        image[pos+1] = 237
        image[pos+19], image[pos+11], image[pos+255] = 5, 127, 1
    for page, value in [(9, 17), (5, 42), (127, 89)]:
        image[page*256:(page+1)*256] = bytes([value])*256
    return image


def note(i, pages=1):
    return Note(entry(i), bytes([i+1])*256*pages)


def relink(image, page, link):
    for pos in (256, 512):
        image[pos+page*2:pos+page*2+2] = link.to_bytes(2, "big")
        image[pos+1] = sum(image[pos+10:pos+256]) % 256


class Offline(unittest.TestCase):
    def test_vectors(self):
        self.assertEqual(parse(blank()), {})
        original = vector()
        n = parse(original)[3]
        self.assertEqual(n.data, b"\x11"*256 + b"*"*256 + b"Y"*256)
        self.assertEqual(title(n), "4E5A5A453031 ABC0.A")
        self.assertEqual(parse(insert(blank(), n))[1].encode(), n.encode())
        self.assertEqual(insert(original, note(1))[832:864], entry(0, 9))

    def test_limits(self):
        full = insert(blank(), note(0, 123))
        self.assertEqual(parse(full)[1].pages, 123)
        with self.assertRaisesRegex(ValueError, "pages"):
            insert(full, note(1))
        image = blank()
        for i in range(16):
            image = insert(image, note(i))
        self.assertEqual(len(parse(image)), 16)
        with self.assertRaisesRegex(ValueError, "directory"):
            insert(image, note(16))

    def test_corruption(self):
        for index in (32, 128, 257, 515, 838, 840):
            image = vector()
            image[index] ^= 2
            with self.subTest(index=index), self.assertRaises(ValueError):
                parse(image)
        for page, link in [(9,9), (127,9), (5,128), (5,3), (5,0), (5,0x105), (6,1)]:
            image = vector()
            relink(image, page, link)
            with self.subTest(link=link), self.assertRaises(ValueError):
                parse(image)
        for image in (blank()[:-1], blank()*2, bytes(32768), b"\xff"*32768):
            with self.assertRaises(ValueError):
                parse(image)
        for pos in (26,28):
            image = blank()
            for start in (32,96,128,192):
                image[start+pos] ^= 1
            with self.assertRaises(ValueError):
                parse(image)

    def test_identity_and_relocation(self):
        image = vector()
        image[768:800] = entry(1)
        with self.assertRaisesRegex(ValueError, "shared"):
            parse(image)
        image[768:800] = entry(0, 6)
        relink(image, 6, 1)
        with self.assertRaisesRegex(ValueError, "duplicate"):
            parse(image)
        with self.assertRaisesRegex(ValueError, "duplicate"):
            insert(vector(), note(0))
        header = bytearray(entry(0))
        header[15] = 42
        other = Note(bytes(header), note(2).data)
        result = parse(insert(vector(), other))
        self.assertEqual(result[3], parse(vector())[3])
        self.assertEqual(result[1].header[7], 6)
        self.assertEqual((result[1].key, result[1].data), (other.key, other.data))

    def test_cli(self):
        with tempfile.TemporaryDirectory(dir=".build") as folder, redirect_stdout(StringIO()):
            a,b,c,d,e = [Path(folder)/n for n in
                         ("F01P01.MPK","F01P02.MPK","a.cpnote","new.mpk","b.cpnote")]
            a.write_bytes(vector())
            b.write_bytes(blank())
            self.assertEqual(cli(["inspect",folder]), 0)
            self.assertEqual(cli(["plan",folder,"F01P01"]), 0)
            self.assertEqual(cli(["plan",folder,"F01P01","--lock","F01P02"]), 1)
            self.assertEqual(cli(["export",a,"3",c]), 0)
            with self.assertRaises(FileExistsError):
                cli(["import",b,c,a])
            self.assertEqual(cli(["import",b,c,d]), 0)
            cli(["export",d,"1",e])
            self.assertEqual(c.read_bytes(), e.read_bytes())
            c.write_bytes(c.read_bytes()[:-1])
            with self.assertRaises(ValueError):
                cli(["import",b,c,Path(folder)/"bad.mpk"])
            self.assertFalse((Path(folder)/"bad.mpk").exists())
            self.assertEqual(a.read_bytes(), vector())
            self.assertEqual(b.read_bytes(), blank())

    def test_backup_folder(self):
        with tempfile.TemporaryDirectory(dir=".build") as folder:
            root = Path(folder)
            files = {f"F{f:02}P{p:02}.MPK": bytes(blank())
                     for f in range(1,6) for p in range(1,10)}
            files["F01P01.MPK"] = bytes(vector())
            files["F01P02.MPK"] = bytes(32768)
            for filename, raw in files.items():
                (root/filename).write_bytes(raw)
            output = StringIO()
            with redirect_stdout(output):
                self.assertEqual(cli(["inspect",root]),1)
                self.assertEqual(cli(["plan",root,"F01P01","--allow",
                                      "4E5A5A453031=F01P02,F01P03,F01P09,F02P01"]),0)
                self.assertEqual(cli(["plan",root,"F01P01","--reserve-pages","121"]),1)
            self.assertIn("F01P02 EXCLUDED",output.getvalue())
            self.assertIn("-> F01P03",output.getvalue())
            self.assertIn("UNPLACED",output.getvalue())
            self.assertEqual({f.name:f.read_bytes() for f in root.iterdir()},files)

    def test_protected(self):
        packs = {"F01P01":{1:note(0)}, "F01P02":{}, "F01P03":{},
                 "F01P09":{}, "F02P01":{}}
        locked = {"F01P02"}
        for source in ["F01P02","F01P09"]:
            with self.assertRaises(ValueError):
                plan(packs, source, locked, {}, 0, 0)
        rules = {note(0).game: {"F01P02","F01P09","F02P01"}}
        move = plan(packs, "F01P01", locked, rules, 0, 0)[0]
        self.assertIsNone(move[1])
        self.assertEqual(move[2], ["F01P03 compatibility"])
        self.assertEqual(plan(packs, "F01P01", locked, {}, 0, 0)[0][1], "F01P03")

    def test_projected_limits(self):
        for target,pages,slots,reason in [
                ([note(0)],0,0,"duplicate"), ([note(2,120)],2,0,"page"),
                ([note(2)],0,14,"note")]:
            packs = {"F01P01":{1:note(0),2:note(1)},"F01P02":{1:target[0]}}
            result = plan(packs,"F01P01",set(),{},pages,slots)
            self.assertEqual(sum(dest is None for _,dest,_ in result),1)
            self.assertIn(reason, str(result))
            self.assertEqual(len(packs["F01P02"]),1)


if __name__ == "__main__":
    Path(".build").mkdir(exist_ok=True)
    if len(sys.argv) == 3 and sys.argv[1] == "--demo":
        folder = Path(sys.argv[2])
        folder.mkdir()
        for name, raw in [("F01P01",vector()), ("F01P02",blank()),
                          ("F01P03",insert(blank(),note(1))), ("F01P09",blank())]:
            with (folder/(name+".MPK")).open("xb") as stream:
                stream.write(raw)
        print("Synthetic test images:",folder)
    else:
        unittest.main()
