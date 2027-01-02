"""Validate all ELF32 physical load ranges and RP2040 UF2 flash pages."""
from pathlib import Path
from struct import unpack_from
import sys

BASE, LIMIT = 0x10000000, 0x100BF000

def check(ok, reason):
    if not ok:
        raise ValueError(reason)

def verify(elf, uf2, *, limit=LIMIT):
    # The shipping 40-bank build retains its original limit. Host layout
    # tests can tighten the boundary, never relax it.
    check(BASE < limit <= LIMIT and limit % 4096 == 0, "invalid flash limit")
    check(elf[:6] == b"\x7fELF\x01\x01", "expected little-endian ELF32")
    phoff = unpack_from("<I", elf, 28)[0]
    stride, count = unpack_from("<HH", elf, 42)
    ranges = []
    for i in range(count):
        kind, off, _, addr, size = unpack_from("<5I", elf, phoff+i*stride)
        if kind == 1 and size:
            check(BASE <= addr and addr+size <= limit, "ELF overlaps reserved flash")
            check(off+size <= len(elf), "truncated ELF")
            ranges.append((addr, elf[off:off+size]))
    check(ranges and len(uf2) and len(uf2)%512 == 0, "empty or truncated image")
    pages = {}
    for pos in range(0,len(uf2),512):
        a,b,flags,addr,n,num,total,family = unpack_from("<8I",uf2,pos)
        check((a,b,flags,family)==(0x0a324655,0x9e5d5157,0x2000,0xe48bff56)
              and unpack_from("<I",uf2,pos+508)[0]==0x0ab16f30, "bad UF2 header")
        check(n==256 and addr%256==0 and BASE<=addr and addr+n<=limit,
              "unsafe UF2 destination")
        check(num==pos//512 and total==len(uf2)//512 and addr not in pages,"bad UF2 sequence")
        pages[addr] = uf2[pos+32:pos+32+n]
    for addr, data in ranges:
        for i, value in enumerate(data,addr):
            check(pages[i & ~255][i%256] == value, "ELF/UF2 mismatch")
    check(min(pages)==BASE,"missing boot page")
    print(f"ELF end {max(a+len(d) for a,d in ranges):#x}, "
          f"UF2 [{min(pages):#x}, {max(pages)+256:#x}), limit {limit:#x}")

if __name__ == "__main__":
    divider = {"--div4": 4, "--div8": 8}.get(sys.argv[-1])
    if divider:
        sys.argv.pop()
    if len(sys.argv) not in (3, 4):
        sys.exit("usage: check_image.py firmware.elf firmware.uf2 [reserved-offset] [--div4|--div8]")
    limit = BASE + int(sys.argv[3], 0) if len(sys.argv) == 4 else LIMIT
    image = Path(sys.argv[2]).read_bytes()
    verify(Path(sys.argv[1]).read_bytes(), image, limit=limit)
    if divider:
        # SDK 1.5.1 boot2_w25q080: disable SSI, set BAUDR via movs r1,#divider.
        check(image[32+24:32+32] == bytes.fromhex(f"00 21 99 60 {divider:02x} 21 59 61"),
              "unexpected boot2 flash divider or boot code, inspect SSI_BAUDR")
