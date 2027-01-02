"""Run from the repository root with a native GCC on PATH."""
from pathlib import Path
import os
import subprocess
import sys

out = Path(".build")
out.mkdir(exist_ok=True)
trace = out / ("trace.exe" if os.name == "nt" else "trace")
subprocess.run(["gcc","-std=c11","-Wall","-Wextra","-Werror","-Itests/usb_stub","-Icode",
                "-DCPAK_V02","code/trace_store.c","code/trace_disk.c","code/msc_disk.c",
                "tests/trace.c","-o",trace],check=True)
subprocess.run([trace],check=True)
subprocess.run([sys.executable,"tests/trace_extract.py"],check=True)
for name, sources in {"session5c":[], "bus_test":[], "fixture_bank":[], "link_test":[], "sram_bench":[], "bus_probe":[], "test":["pak"], "session":["pak","session"], "volume":["volume"],
                      "layout":["layout"], "game_window":["game_window","layout","config","navigation","pak"],
                      "navigation":["layout","pak","config","navigation"]}.items():
    binary = out / (name + (".exe" if os.name == "nt" else ""))
    subprocess.run(["gcc","-std=c11","-Wall","-Wextra","-Werror","-Icode",
                    *(f"code/{x}.c" for x in sources), f"tests/{name}.c","-o",binary], check=True)
    args = [out / "phase6-64k.mpk"] if name == "game_window" else []
    subprocess.run([binary,*args],check=True)
    if name == "layout":
        sys.path.insert(0,str(Path("code").resolve()))
        from layout_image import check_layout_images
        reserved = int(subprocess.check_output([binary, "--reserved-offset"]))
        check_layout_images(reserved)
bank_persist = out / ("bank_persist.exe" if os.name == "nt" else "bank_persist")
subprocess.run(["gcc","-std=c11","-Wall","-Wextra","-Werror","-Icode","-DCPAK_BANK_PERSIST",
                "tests/session5c.c","-o",bank_persist],check=True)
subprocess.run([bank_persist],check=True)
volume45 = out / ("volume45.exe" if os.name == "nt" else "volume45")
subprocess.run(["gcc","-std=c11","-Wall","-Wextra","-Werror","-Icode","-DCPAK_V02",
                "code/layout.c","code/volume.c","tests/volume.c","-o",volume45],check=True)
subprocess.run([volume45],check=True)
msc = out / ("msc.exe" if os.name == "nt" else "msc")
subprocess.run(["gcc","-std=c11","-Wall","-Wextra","-Werror","-Itests/usb_stub","-Icode",
                "-DCPAK_V02","code/layout.c","code/volume.c","code/msc_disk.c",
                "tests/msc.c","-o",msc],check=True)
subprocess.run([msc],check=True)
device45 = out / ("device45.exe" if os.name == "nt" else "device45")
subprocess.run(["gcc","-std=c11","-Wall","-Wextra","-Werror","-Icode","-DCPAK_V02",
                "code/layout.c","code/config.c","code/navigation.c","code/pak.c",
                "code/volume.c","code/device45.c","tests/device45.c","-o",device45],check=True)
subprocess.run([device45],check=True)
console = out / ("console45.exe" if os.name == "nt" else "console45")
subprocess.run(["gcc","-std=c11","-O2","-Wall","-Wextra","-Werror","-Icode",
                "-DCPAK_V02","-DCPAK_UNIFIED","code/layout.c","code/config.c",
                "code/device45.c","code/batch.c","code/console45.c","tests/console45.c",
                "code/live45.c","code/navigation.c","code/pak.c",
                "-o",console],check=True)
subprocess.run([console],check=True)
watch = out / ("watch45.exe" if os.name == "nt" else "watch45")
subprocess.run(["gcc","-std=c11","-O2","-Wall","-Wextra","-Werror","-Icode",
                "-DCPAK_V02","-DCPAK_UNIFIED","-DCPAK_WATCH45","code/layout.c","code/config.c",
                "code/device45.c","code/batch.c","code/console45.c","tests/console45.c",
                "code/live45.c","code/navigation.c","code/pak.c","-o",watch],check=True)
subprocess.run([watch],check=True)
idle = out / ("idle45.exe" if os.name == "nt" else "idle45")
subprocess.run(["gcc","-std=c11","-O2","-Wall","-Wextra","-Werror","-Icode",
                "-DCPAK_V02","-DCPAK_UNIFIED","-DCPAK_IDLE45","code/layout.c","code/config.c",
                "code/device45.c","code/batch.c","code/console45.c","tests/console45.c",
                "code/live45.c","code/navigation.c","code/pak.c","-o",idle],check=True)
subprocess.run([idle],check=True)
subprocess.run([sys.executable,"tests/fat.py"],check=True)
unified = out / ("unified.exe" if os.name=="nt" else "unified")
subprocess.run(["gcc","-std=c11","-Wall","-Wextra","-Werror","-Itests/usb_stub","-Icode",
                "-DCPAK_V02","-DCPAK_UNIFIED","code/layout.c","code/config.c","code/pak.c",
                "code/navigation.c","code/volume.c","code/msc_disk.c","tests/unified.c","-o",unified],check=True)
subprocess.run([unified],check=True)
subprocess.run([sys.executable,"tests/unified.py"],check=True)
subprocess.run([sys.executable,"tests/offline.py"],check=True)

from tempfile import TemporaryDirectory
sys.path.insert(0,str(Path("tools").resolve()))
from extract_stock import extract
with TemporaryDirectory(dir=out) as tmp:
    dest = Path(tmp)/"stock"
    packs = [bytes([i])*32768 for i in range(10)]
    extract(bytes(0x1b0000)+b"".join(packs),dest)
    assert [p.read_bytes() for p in sorted(dest.glob("*.MPK"))] == packs
    print("PASS stock extraction including distinct ninth and tenth images")

if len(sys.argv) > 1:
    import struct
    from check_image import verify, LIMIT
    elf = Path(sys.argv[1])
    raw = elf.read_bytes()
    uf2 = elf.with_suffix(".uf2").read_bytes()
    limit = 0x10000000 + reserved if "v02" in elf.name else LIMIT
    if any(tag in elf.name for tag in ("phase5a2-trace", "phase5a3-prompt", "phase6-bank-trace", "phase6-bank-bench", "phase5b-bench", "phase5b1-link", "phase5b2-master", "phase5b3-master", "phase5b4-master", "fixture-idle-master", "fixture-bank-master", "phase5c1-volatile")):
        limit = 0x10060000
    console_build = any(tag in elf.name for tag in ("phase5c4-console45", "phase5c5-live45", "phase5c5b-watch45", "phase5c5c-idle45", "phase5c7-clone-c1", "phase5c7c-clone-c1", "phase5c7e-clone-c1"))
    console_build |= elf.stem == "CPAK2040-1.0-rc1"
    if "phase5c3-isolated" in elf.name or "phase5c7a-check" in elf.name or "phase5c7b-check" in elf.name or console_build:
        limit = 0x10040000
    if "phase6-bank-persist" in elf.name:
        limit = 0x1001e000
    expanded_console = "phase6-console-layout" in elf.name or elf.stem == "CPAK2040-Expanded-1.0.0-rc2"
    if expanded_console:
        limit = 0x10010000
        binary = out / ("console_layout.exe" if os.name=="nt" else "console_layout")
        subprocess.run(["gcc","-std=c11","-O2","-Wall","-Wextra","-Werror","-Icode","-DCPAK_V02",
                        "-DCPAK_UNIFIED","-DCPAK_USB_LAYOUT","-DCPAK_CONSOLE_LAYOUT","-DCPAK_IDLE45",
                        "code/batch.c","code/config.c","code/layout.c","code/navigation.c","code/pak.c",
                        "code/console45.c","code/live45.c","tests/console_layout.c","-o",binary],check=True)
        subprocess.run([binary],check=True)
    if "--batch" in sys.argv[2:]:
        limit = min(limit, 0x1008b000)
        binary = out / ("batch.exe" if os.name == "nt" else "batch")
        subprocess.run(["gcc","-std=c11","-O2","-Wall","-Wextra","-Werror","-Icode",
                        "code/batch.c","tests/batch.c","-o",binary],check=True)
        subprocess.run([binary],check=True)
        if "phase6-usb-layout" in elf.name or expanded_console:
            binary = out / ("usb_layout.exe" if os.name=="nt" else "usb_layout")
            subprocess.run(["gcc","-std=c11","-O2","-Wall","-Wextra","-Werror","-Icode",
                            "-DCPAK_V02","-DCPAK_UNIFIED","-DCPAK_USB_LAYOUT","code/batch.c","code/config.c",
                            "code/layout.c","code/navigation.c","code/pak.c","code/volume.c","tests/usb_layout.c",
                            "-o",binary],check=True)
            subprocess.run([binary],check=True)
        if "phase4.6" in elf.name or console_build:
            binary = out / ("unified_hid.exe" if os.name=="nt" else "unified_hid")
            subprocess.run(["gcc","-std=c11","-O2","-Wall","-Wextra","-Werror","-Itests/usb_stub","-Icode",
                            "-DCPAK_V02","-DCPAK_UNIFIED","code/layout.c","code/volume.c","code/msc_disk.c",
                            "code/batch.c","code/batch_usb.c","tests/unified_hid.c","-o",binary],check=True)
            subprocess.run([binary],check=True)
    verify(raw,uf2,limit=limit)
    for fmt in ("ELF","UF2"):
        a,b = bytearray(raw),bytearray(uf2)
        if fmt == "ELF":
            phoff = struct.unpack_from("<I",a,28)[0]
            struct.pack_into("<I",a,phoff+12,limit)
        else:
            struct.pack_into("<I",b,16,limit)
        try:
            verify(a,b,limit=limit)
        except ValueError as exc:
            assert "overlaps" in str(exc) or "unsafe" in str(exc)
        else:
            raise AssertionError(fmt+" overlap accepted")
    print("PASS simulated ELF and UF2 overlap rejected")
