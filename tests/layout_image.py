"""Boundary fixtures for the proposed map, independent of any target build."""
from struct import pack_into

from check_image import BASE, verify


def check_layout_images(reserved_offset):
    limit = BASE + reserved_offset
    assert limit == 0x10095000
    # Minimal ELF32 with boot and final load segments. UF2 pads both pages.
    elf = bytearray(384)
    elf[:6] = b"\x7fELF\x01\x01"
    pack_into("<I", elf, 28, 52)
    pack_into("<HH", elf, 42, 32, 2)
    pack_into("<5I", elf, 52, 1, 116, BASE, BASE, 1)
    pack_into("<5I", elf, 84, 1, 117, limit-256, limit-256, 255)

    def pages(*addresses):
        data = bytearray(512 * len(addresses))
        for i, addr in enumerate(addresses):
            pack_into("<8I", data, i*512, 0x0a324655, 0x9e5d5157, 0x2000,
                      addr, 256, i, len(addresses), 0xe48bff56)
            pack_into("<I", data, i*512+508, 0x0ab16f30)
        return data

    def reject(raw, blocks, reason):
        try:
            verify(raw, blocks, limit=limit)
        except ValueError as exc:
            assert reason in str(exc), exc
        else:
            raise AssertionError("unsafe image accepted")

    safe = pages(BASE, limit-256)
    verify(elf, safe, limit=limit)  # one byte of final-page padding
    pack_into("<I", elf, 84+16, 256)
    verify(elf, safe, limit=limit)  # exact exclusive boundary
    reject(elf, pages(BASE, limit-256, limit), "unsafe UF2")
    reject(elf, pages(BASE, limit-255), "unsafe UF2")
    pack_into("<I", elf, 84+16, 257)
    reject(elf, safe, "ELF overlaps")
    pack_into("<5I", elf, 84, 1, 117, limit, limit, 1)
    reject(elf, safe, "ELF overlaps")
    print("PASS v0.2 reserved-sector checks for ELF load ranges and padded UF2 pages")
