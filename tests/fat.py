"""Walk FAT12 directly, independently of the firmware's geometry constants."""
from pathlib import Path
from hashlib import sha256


def u(data, pos, size=2):
    return int.from_bytes(data[pos:pos+size], "little")

for count, filename, label, serial in [(40,"backup.img",b"CPAK2040",0x2040),
                                       (45,"backup45.img",b"CPAK2040V2",0x2045)]:
    disk = (Path(".build")/filename).read_bytes()
    per_folder = count//5
    block, spc, reserved, copies = u(disk,11), disk[13], u(disk,14), disk[16]
    entries, sectors, size = u(disk,17), u(disk,19), u(disk,22)
    assert (block, spc, reserved, copies, entries) == (512,4,1,1,48)
    assert (sectors,size) == ((2887,3) if count==45 else (2566,2))
    assert disk[43:54].rstrip() == label and u(disk,39,4) == serial
    assert disk[510:512] == b"\x55\xaa" and sectors*block == len(disk)
    fat = disk[reserved*block:(reserved+size)*block]
    root = (reserved+size*copies)*block
    data = root + (entries*32+block-1)//block*block
    cluster = block*spc
    assert fat[:3] == b"\xf8\xff\xff" and cluster == 2048
    assert disk[root:root+11] == disk[43:54] and disk[root+11]==8
    assert disk[root+(count+1)*32] == 0
    used, hashes = set(), set()
    for i in range(count):
        start = root + (i+1)*32
        entry = disk[start:start+32]
        assert entry[:11] == f"F0{i//per_folder+1}P0{i%per_folder+1}  MPK".encode()
        c = u(entry,26)
        image = bytearray()
        while c < 0xff8:
            assert c >= 2 and c not in used
            used.add(c)
            pos = data+(c-2)*cluster
            image.extend(disk[pos:pos+cluster])
            c = (u(fat,c*3//2) >> (4*(c%2))) & 4095
        assert len(image) == u(entry,28,4) == 32768
        expected = bytes((i*7+j//512+j%251)%256 for j in range(i*32768,(i+1)*32768))
        assert image == expected
        hashes.add(sha256(image).digest())
    assert len(hashes) == count and used == set(range(2,2+count*16))
    assert data + len(used)*cluster == len(disk)
    print(f"PASS {count} unique SHA-256 digests, {len(used)} disjoint FAT12 clusters")
