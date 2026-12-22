# Phase 2 — Navigation and persistent configuration

**PASS on the host.** Base and current HEAD are
`febab86edd4ef5bc34d1f681a693ba3cae142957` on `45-banks-configurable`.
The results cover working tree changes. No v0.2 device driver, provisioning
command, USB volume or console bus is enabled.

## Navigation behavior

[navigation.c](../../code/navigation.c) uses the Phase 1 mapper. The selection
is the global physical start index. LED counts come from logical folder and
pack numbers. Four short clicks select P09. Repeating them on P09 restarts
the nine-pulse confirmation without reloading or restarting the settle timer.
If a previous change is still due for persistence, it remains due.

[pak.c](../../code/pak.c) shares timing and LED code with the 40-bank build.
The new decoder waits through bounce on a follow-up press that starts before
expiry. A raw press starting exactly at expiry starts another group. Five
or more short clicks, three or more long presses and mixed groups do nothing.
The legacy decoder retains its three-click ceiling.

Eight commands fit in the FIFO. Overflow cancels the unacknowledged batch
and latches a fault indicator until restart. Pending saves can still drain.
USB is terminal. Further queued requests are refused once a USB request
is pending. USB entry waits for verified save completion and a settled
selection. Navigation stays frozen after entry.

The owner supplies two separate buffers. The spare holds either a snapshot
or a staged destination. Console writes during simulated storage mark the
active buffer dirty again. A write during a load prevents publication of
the staged image. Store failure schedules a retry after five quiet seconds.
Load or selection verification failure blocks navigation. These are ordered
callback tests, not proof of multicore synchronization. In particular,
the two 128 KiB buffers used for the largest host cases are not a target RAM plan.

## Proposed on-flash records

[config.c](../../code/config.c) uses a simulated sector backend. Each record
occupies the first 256-byte page of a dedicated 4 KiB sector. Layout copies
start at offsets 0x095000 and 0x096000. Selection uses 0x097000. Erasing
and replacing a record requires readback verification. No native C structs
are serialized.

| Byte range | Contents |
|---|---|
| 0–3 | ASCII LAY or SEL followed by version byte 1 |
| 4–7 | Nonzero layout generation, little-endian |
| 8–12 | Five start masks in folder order |
| 13 | Physical start index 0–44 for selection, FF for layout |
| 14–251 | FF padding |
| 252–255 | Little-endian CRC-32/ISO-HDLC of bytes 0–251 |

The runtime supplies the supported span limit. A record cannot raise it.
Selection is tied to both masks and generation. A damaged, stale or invalid
selection defaults to F01/P01 without writing on boot. A changed selection
settles for two seconds before programming, with writes deferred during
an observed gesture or pending save.

### First provisioning and recovery

1. Boot only reads metadata. Two matching valid records give MIRRORED.
   One valid record with a bad-CRC or erased peer gives DEGRADED and
   permits operation without automatic repair.
2. No valid layout, unreadable metadata, unsupported checksummed records,
   or two valid records that disagree give RECOVERY. Block normal writes,
   navigation and USB commands. A higher generation alone cannot tell us
   whether the underlying pack data was converted. Do not guess.
3. For an explicitly approved first initialization after verified backups,
   supply five FF masks, generation 1 and a trusted limit of one unit.
   The offline model writes and verifies one sector at a time. Repeating
   the identical request skips good copies and can complete an interrupted
   prefix followed by erased bytes. It never writes the pack region.
4. With one exact approved copy, explicit maintenance can repair a damaged
   peer. A conflicting checksummed peer or unrecognized nonblank records
   without a trusted copy require external review and verified backups.
   Do not erase them automatically. Real-device recovery tooling and
   transactional layout changes remain separate work.

## Evidence

| Status | Checks |
|---|---|
| PASS | Full single-click cycles for 108 masks × five folders, fixed P09, sparse numbering, folder wraps, repeated shortcut and rapid feedback replacement |
| PASS | Both-edge bounce, 1499/1500 ms holds, 350/1000 ms grouping boundaries, held presses, timer wrap, mixed/excess groups and both USB commands |
| PASS | Dirty F02/P03 to P09, repeated writes, failed store and retry, writes injected during store and load, queue ordering and overflow, failed load, internal-bank bounds |
| PASS | Restart, selection settle and fallback, stale generation, span limits, conflicting records, explicit repair, damaged readback, overlapping or undersized buffers |
| PASS | 512 interrupted layout programs covering 0–255 bytes written in either page, plus a torn selection. This does not simulate every possible electrical failure |
| PASS | Phase 1, 40-bank host, independent FAT12, Windows temporary-file and legacy Pico build regressions |
| NOT RUN | Physical power interruption, Pico v0.2 operation, N64 timing, live saves and expanded-capacity compatibility |

During development the strict build flagged a comparison of two enum types.
The alignment assertion now checks sector divisibility. A boundary test
also exposed premature dispatch on bounce after a reserved press. Both
issues were corrected and the tests rerun.

## Reproduction

Use the [Windows build environment](../development.md) from the repository
root. Host tests also run with just native GCC and Python via `python tests/run.py`.

```powershell
gcc -std=c11 -O3 -Wall -Wextra -Werror -pedantic -Icode code/layout.c code/pak.c code/config.c code/navigation.c tests/navigation.c -o .build/navigation-opt.exe
./.build/navigation-opt.exe
cmake -S code -B .build/phase2-regression -G Ninja -DPICO_BOARD=pico -DCMAKE_BUILD_TYPE=Release
cmake --build .build/phase2-regression
python tests/run.py .build/phase2-regression/CPAK2040-40-standalone-dev.elf
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /warnaserror /optimize /out:.build\PakFilesTests.exe tools\windows\PakFiles.cs tests\PakFilesTests.cs
./.build/PakFilesTests.exe
```

The isolated 40-bank regression build produced a 28,040-byte binary,
four bytes smaller than the prior 28,044-byte build. Estimated static
RAM is 140,424 bytes including linker stack reservations. ELF ends at
0x10006D88 and padded UF2 at 0x10006E00. The rebuilt UF2 under
`.build/phase2-regression/` differs from the prior image. Existing files
under `artifacts/` were left alone. No compiler warnings in the
final runs. Git reported Windows line-ending conversion notices.
