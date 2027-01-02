"""Read the simulated FAT12 image without using firmware geometry constants."""
import sys
from pathlib import Path
import tempfile
import struct
import zlib

sys.path.insert(0, str(Path("tools").resolve()))
from extract_trace import decode, extract


def files(suffix):
    disk = Path(".build/trace"+suffix+".img").read_bytes()

    def u(i, n=2):
        return int.from_bytes(disk[i:i+n], "little")

    block, cluster = u(11), u(11)*disk[13]
    fat, size = u(14)*block, u(22)*block
    root = fat+disk[16]*size
    data = root+((u(17)*32+block-1)//block)*block
    assert u(19)*block == len(disk) and disk[510:512] == b"\x55\xaa"
    assert disk[fat:fat+size] == disk[fat+size:root]
    assert disk[root:root+11].rstrip() == b"CPAKTRACE"
    found, used = {}, set()
    for pos in range(root+32, data, 32):
        if not disk[pos]:
            break
        c, payload = u(pos+26), bytearray()
        while c < 0xff8:
            assert c >= 2 and c not in used
            used.add(c)
            start = data+(c-2)*cluster
            payload.extend(disk[start:start+cluster])
            c = (u(fat+c*3//2) >> (4*(c%2))) & 4095
        n = u(pos+28, 4)
        assert len(payload)-cluster < n <= len(payload) and not any(payload[n:])
        found[disk[pos:pos+11]] = payload[:n]
    return found


for suffix in ("-empty", "-invalid"):
    assert set(files(suffix)) == {b"STATUS  TXT"}
with tempfile.TemporaryDirectory(dir=".build") as temp:
    root = Path(temp)
    for suffix in ("", "-partial"):
        data = files(suffix)[b"TRACE   BIN"]
        for offset in (0, 252, 256, len(data)-1):
            data[offset] ^= 1
            try:
                decode(data)
                raise AssertionError("corruption accepted")
            except ValueError:
                pass
            data[offset] ^= 1
        (root/"TRACE.BIN").write_bytes(data)
        folder, report = extract(root, root)
        assert (folder/"TRACE.BIN").read_bytes() == data
        assert report["board"] == "0102030405060708"
        assert report["OE"]["OE"]["min_ns"] == 80
        assert len((folder/"OE.csv").read_text().splitlines()) == 15361
        if not suffix:
            assert report["WE"]["WE"]["max_ns"] == 40
            assert "b01011010 b" in (folder/"WE.vcd").read_text()
        else:
            assert report["WE"]["invalid"] == ["timeout", "short transfer"]
            assert not (folder/"WE.csv").exists()
    data[:8] = b"CPAKTR02"
    first = [3 << 27]*4096
    first[1024:1040] = [1 << 27]*16
    data[256:] = struct.pack("<8192I", *(first*2)) + bytes(4*(30720-8192))
    struct.pack_into("<II", data, 36, zlib.crc32(data[256:61696]), zlib.crc32(data[61696:]))
    struct.pack_into("<I", data, 252, zlib.crc32(data[:252]))
    (root/"TRACE.BIN").write_bytes(data)
    folder, report = extract(root, root)
    assert report["Retry_selected"]["edge_ns"] == 8192
    assert report["Retry_first"]["WE_falls_GP26_low_ns"] == [8192]
    assert "invalid" in report["Repair_first"]
    assert "/*DATA*/" not in (folder/"viewer.html").read_text(encoding="utf8")
    data[:8] = b"CPAKTR03"
    struct.pack_into("<I", data, 20, 32)
    idle, write = 7 << 26, 3 << 26
    samples = [write, idle]  # Clipped pulse at the window boundary.
    for address in range(32):
        samples.extend([write | (1 << 15) | address] * 7 + [idle] * 240)
    samples.extend([idle] * (15360 - len(samples)))
    data[256:61696] = struct.pack("<15360I", *samples)
    struct.pack_into("<I", data, 36, zlib.crc32(data[256:61696]))
    struct.pack_into("<I", data, 252, zlib.crc32(data[:252]))
    (root/"TRACE.BIN").write_bytes(data)
    folder, report = extract(root, root)
    assert report["nominal_sample_ns"] == 128
    assert report["OE"]["WE_low_at_window_start"]
    assert report["OE"]["WE"]["min_ns"] == 896
    assert report["OE"]["WE_GP26_high_runs"] == [{"first_ns": 256, "first_address": 0,
        "sampled_data": 1, "last_address": 31, "complete_pulses": 32}]
    assert "#1966080" in (folder/"OE.vcd").read_text(encoding="ascii")
    assert "tickNs=128" in (folder/"viewer.html").read_text(encoding="utf8")
print("PASS independent FAT12 walk, rejection of corruption, CSV, VCD, prompt windows and viewer export")
