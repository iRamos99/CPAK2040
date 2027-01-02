"""Independent checks of the phase 4.6 FAT12 image."""
from pathlib import Path
from zlib import crc32

disk = Path(".build/unified.img").read_bytes()
def number(data, offset, size=2):
    return int.from_bytes(data[offset:offset+size], "little")

assert len(disk) == 6990*512 and disk[510:512] == b"\x55\xaa"
assert disk[43:54] == b'CPAK46USB  ' and number(disk,39,4)==0x4601
assert [number(disk,i) for i in [11,14,17,19,22]] == [512,1,48,6990,6]
assert disk[13]==4 and disk[16]==1
fat=disk[512:3584]
root=disk[3584:5120]
assert root[:11]==disk[43:54] and root[11]==8 and fat[:3]==b'\xf8\xff\xff'
seen=set()
files=[]
names=[f"F0{i//9+1}P0{i%9+1}  MPK".encode() for i in range(45)]+[b'DEVICE  BIN',b'FLASH   BIN']
for i,name in enumerate(names):
    entry=root[32*(i+1):32*(i+2)]
    assert entry[:11]==name and entry[11]==0x21
    c=number(entry,26)
    size=number(entry,28,4)
    data=bytearray()
    while c<4088:
        assert 2<=c<=1746 and c not in seen
        seen.add(c)
        pos=5120+(c-2)*2048
        data.extend(disk[pos:pos+2048])
        c=(number(fat,3*c//2)>>(4*(c%2)))&4095
    assert len(data)==((size+2047)//2048)*2048 and not any(data[size:])
    files.append(bytes(data[:size]))
report,raw=files[-2:]
assert len(seen)==1745 and len(report)==64 and len(raw)==2097152
assert report[:16]==b'CPAK46U1'+bytes(range(1,9))
assert [number(report,j,4) for j in range(16,48,4)]==[2097152,0x98000,32768,45,1,44,crc32(raw),7]
assert crc32(report[:60])==number(report,60,4)
assert len(set(files[:45]))==45 and all(len(x)==32768 for x in files[:45])
assert b''.join(files[:45])==raw[0x98000:]
print("PASS 47 files, 1745 disjoint clusters, CRC and all 45 MPK views")
