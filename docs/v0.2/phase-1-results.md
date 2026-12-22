# Phase 1 — Geometry and layout results

**PASS, host only.** Starting and current HEAD: `43d260e590bd1fe4d64b02159f7dc58fd9add2f8`
on `45-banks-configurable`. These results cover the working tree changes.
The current firmware and Windows utility still use 40 standard packs.

## Mapping contract

[layout.h](../../code/layout.h) and [layout.c](../../code/layout.c) use
zero-based indices and flash-relative byte offsets. Supply five start masks
and a trusted maximum span in units. Validation covers all folders before
returning a mapping. A missing P01 start or unsupported span anywhere blocks
the whole layout, including P09. No lookup performs flash I/O.

| Call | Meaning |
|---|---|
| `layout_valid` | Validate the complete layout against the model ceiling of four units |
| `layout_pack` | Resolve a folder and logical pack, rejecting unused numbers before P09 |
| `layout_owner` | Find the logical owner of any physical unit. Subtract its first index for the internal bank |
| `layout_selection` | Resolve a saved start index and reject interior units |
| `layout_range` | Bound a nonempty byte transfer to one logical image |
| `layout_window` | Bound a nonempty transfer to one internal 32 KiB window |

The mapper validates and scans masks on each lookup. This is a host reference
for later setup and staging. Do not put these scans in the timing-sensitive
GPIO loop. No capacity beyond 32 KiB has been approved for device use.

## Evidence

| Check | Result |
|---|---|
| Physical geometry | **PASS** — 45 aligned units cover [0x098000, 0x200000) exactly. Last byte 0x1FFFFF |
| All folder masks | **PASS** — [independent compositions](../../tests/layout.c) matched all 256 masks for each of five folders and four limits. Valid counts per folder were 1, 34, 81 and 108 for 32, 64, 96 and 128 KiB |
| Pack ownership | **PASS** — forward and reverse maps, sparse logical numbers, five fixed P09s, mixed folders, interior-selection rejection and final internal banks |
| Bounds | **PASS** — checked empty, oversized and wraparound requests, unit crossings inside one MPK, forbidden game-window crossings and transfers beyond packs or folders |
| Flash reservations | **PASS** — two layout sectors at 0x095000 and 0x096000, selection at 0x097000, leaving 596 KiB below metadata. [Synthetic images](../../tests/layout_image.py) accepted the exact boundary and one-byte padding. A one-byte ELF overrun and an extra UF2 page were rejected |
| Baseline regressions | **PASS** — navigation, LED, selection, simulated saves, FAT12, USB restore, stock extraction, existing ELF/UF2 and Windows file tests |
| v0.2 target, standalone Pico and N64 | **NOT RUN** — outside the host-only phase |

The host runner obtains the proposed reserved offset from the compiled C
model. [check_image.py](../../code/check_image.py) accepts a stricter test
limit. The current 40-bank build still uses 0x100BF000. Phase 3 must wire
the final map into the target build and inspect the actual artifacts.

## Reproduce from the repository root

Windows PowerShell, MinGW GCC 16.1.0 and Python 3.15.0. Run `python tests/run.py`
without the optional ELF if the baseline artifacts are absent.

```powershell
$env:Path="C:\msys64\mingw64\bin;$env:Path"
python tests/run.py .build/dev/CPAK2040-40-standalone-dev.elf
gcc -std=c11 -O3 -Wall -Wextra -Werror -pedantic -Icode code/layout.c tests/layout.c -o .build/layout-opt.exe
./.build/layout-opt.exe
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /warnaserror /optimize /out:.build\PakFilesTests.exe tools\windows\PakFiles.cs tests\PakFilesTests.cs
./.build/PakFilesTests.exe
```

No compiler warnings. Git reported Windows line-ending conversion notices.
Test binaries and generated fixtures stay under the ignored build directory
or in temporary storage. No new UF2 was produced.
