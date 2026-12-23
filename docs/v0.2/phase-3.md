# Phase 3 — Standalone 45-pack Pico and Windows Pack Manager

**Software and standalone acceptance PASS. Four Phase 3.1 restores passed without Event 51.** Base revision
`2f7c2daf0d13f354ee25280700692bbacf346714` on `45-banks-configurable`.
The original non-W 2 MiB Pico runs at 250 MHz with GPIO25 for the LED.
Core 1 stays parked. No N64 bus service or expanded pack sizes are enabled.

## Phase 3.1 Windows restore follow-up

Base commit b53f8b0. Host tests and target build **PASS**. Physical restores **PASS**.
The user observed F05/P09 retained across the update. On 2026-12-22 the
four safety copies matched the hash-verified pre-update baseline. Final
backup-mode readback matched these source files byte for byte.

| Local safety copy time | Target | Source |
|---|---|---|
| 19:40:18 | F01/P09 | file_4.mpk |
| 19:42:59 | F01/P01 | file_2.mpk |
| 19:44:22 | F03/P05 | file_5.mpk |
| 19:45:45 | F05/P09 | file_1.mpk |

All 45 files were 32,768 bytes. The other 41 were unchanged. Windows
recorded no new Disk 51 through 19:46:46 (last warning at 17:35:35).
The four restores passed on this setup. A complete power cycle before
the final readback has not yet been confirmed.

The five original events reported
WRITE(10) at LBA 4 for three sectors, with DATA PROTECT, ASC/ASCQ 27/00.
This matches the entire root directory. The log does not contain the
payload or identify the exact command boundary at which rejection occurred.

A host regression reproduced rejection of a second root flush after a
successful restore. On v0.2 only, the MSC gate now lets the volume inspect
subsequent writes. After commit it accepts only complete root sectors
identical to the RAM header except for MEMPAK case and time fields
(bytes 44 through 51 and 54 through 57 in the first sector). No MPK,
allocation, name, size, attribute or other entry can change. No second
flash commit is possible through this path. Legacy behavior is unchanged.

The 500 ms delay starts again after each WRITE(10) status completion.
Read data callbacks inhibit reset through read status completion. A lost
write status can leave the device waiting for completion. The callbacks
cannot observe a command before TinyUSB delivers its first data chunk.
This is a quiet interval, not a host eject guarantee.

Run the standalone build and tests below. The new native MSC test uses
a TinyUSB stub for callbacks. The original 40-pack target also rebuilt.
The v0.2 ELF ends at 0x100089F8 (35,320 firmware bytes). The 70,656-byte
UF2 programs [0x10000000, 0x10008A00), below 0x10095000. Estimated static
SRAM including stacks is 148,280 of 270,336 bytes. BOOTSEL sampling is
at 0x20007620 and flash erase/program at 0x20008200 and 0x20008280.
The staged candidate is `artifacts/CPAK2040-v02-45-phase3.1-dev.uf2`
with SHA-256 `D871278590C0A24F759F01657E5B85FE10B280D24687CD589E760B01DD39D635`.

On the already provisioned test Pico, use only the standalone candidate
after backup and approval. Do not provision again. Record the start time,
restore a different disposable pattern with Pack Manager and check the
System log for Disk 51 during each restore. Confirm automatic reboot,
readback and unchanged neighbors against the immediately preceding backup.
Repeat the edge, middle and P09 cases and cold-start checks below. Report
Windows errors separately even if every byte matches.

## First use on the approved test Pico

**Never use USB while the Pico is connected to a controller.** Use disposable
data. Do not disconnect during programming. Never format or repair the USB
volume. Each UF2 boots immediately after copying. The provisioning utility
writes metadata on boot. Use it only for an approved first initialization.

1. Before changing a used device, enter the **old 40-pack backup mode** with
   one long hold after startup. Use the old Pack Manager to save all 40 to a
   fresh folder. Verify all lengths and hashes against the mounted drive.
   Stop on any mismatch. Eject and disconnect when idle.
2. After explicit approval, hold BOOTSEL while connecting the Pico. Release
   when the RPI-RP2 bootloader appears. Check INFO_UF2.TXT for RPI-RP2.
   Copy only `CPAK2040-v02-PROVISION-45.uf2`. It initializes the two layout
   records for generation 1, five FF masks. Wait for repeated half-second
   on/off pulses. A persistent solid LED indicates a fault. Stop on a fault.
3. After successful provisioning, re-enter the ROM bootloader by reconnecting
   with BOOTSEL held. Copy `CPAK2040-v02-45-standalone-dev.uf2`. This is
   the normal development image. For later firmware updates to this same
   layout, skip the provisioning utility. An untrusted layout yields a solid
   LED and blocks normal operation. Never treat that as permission to erase.
4. On the first normal boot expect one slow pulse, a pause, then one fast
   pulse. The normal firmware reads layout records and persists a changed
   selection after two settled seconds. It cannot program layout records.

No automatic migration or initialization of the 45 MPKs occurs. The five
new physical units precede the old region. Old global slot 1 now occupies
F01/P06, and slot 40 occupies F05/P09. Old selection metadata at 0x0BF000
lies inside F01/P05. Expect raw, possibly unformatted bytes there. Rollback
also changes ownership. Keep the original backup separate.

## LED observation on the test Pico

The selected pack is loaded before navigation feedback starts. Folder
changes select P01 and blink only the folder number. Startup shows both.
The user observed a brief extra flash after F01 through F03 but no separate
flash after F04, F05 or P09. This matches the flash busy indicator during
selection metadata programming. For an idle changed selection, the write
is due after 2 seconds, during the fourth slow pulse (1.80 to 2.10 s)
or ninth fast pulse (1.92 to 2.04 s). No write is needed if the saved
selection already matches. Do not count this flash as a navigation pulse
or rely on it to confirm persistence. Verify by cold start.

## Standalone acceptance checklist

- Verify single clicks through P08 → P09 → P01. Double and triple clicks
  advance and reverse folders with wrap and reset to P01. Four clicks in
  each folder go straight to P09 with nine fast pulses. Repeat there for
  identification. Five clicks and mixed groups must do nothing. Check input
  during blinks and allow 350 ms after a short group. Wait for settled
  selection and completed LED activity before each power cycle.
- Enter backup with one two-second hold after startup. Open
  `CPAK2040-Pack-Manager-v02-45.exe` and refresh. Check 45 distinct names
  F01P01.MPK through F05P09.MPK, each 32,768 bytes. Back up all 45 and
  verify SHA256SUMS.txt plus LAYOUT.txt. Identical blank contents are normal.
  Check that the old manager does not enable restore.
- Eject and reconnect normally. Select a disposable destination, wait for
  persistence, then use two two-second holds with a half-second gap. Wait
  five seconds after mounting. Only MEMPAK.MPK should appear. Zero free space
  is intentional. Use the matching manager for an exclusive in-place write.
  Confirm the displayed destination and safety copy. Do not use Explorer
  replacement, deletion or truncation.
- After automatic reset, enter backup on the same Pico, refresh and verify
  the restore. Compare a fresh full backup to the previous hashes. Only the
  selected file should differ. Repeat with different test patterns on
  F01/P01, F01/P09, F05/P09 and a middle slot. Record Windows disk events,
  including event 51 during reset, independently of readback. Check retention
  after a cold start. Do not assume power-loss atomicity.

## Build and reproduce

Use the [Windows environment and pinned tools](../development.md#build-and-test).
The default CMake and PowerShell builds still target the legacy 40-pack version.
Use separate directories to avoid reusing cached options.

```powershell
cmake -S code -B .build/phase3-v02 -G Ninja -DPICO_BOARD=pico -DCMAKE_BUILD_TYPE=Release -DCPAK_V02=ON -DCPAK_PROVISION=OFF
cmake --build .build/phase3-v02
cmake -S code -B .build/phase3-provision -G Ninja -DPICO_BOARD=pico -DCMAKE_BUILD_TYPE=Release -DCPAK_V02=ON -DCPAK_PROVISION=ON
cmake --build .build/phase3-provision
python tests/run.py .build/phase3-v02/CPAK2040-v02-45-standalone-dev.elf
.\tools\windows\build.ps1 -V02
```

CMake runs the ELF and UF2 guard after linking. The two UF2s come from
their respective build directories. The Windows build writes the EXE to
`artifacts/`. Verified UF2 copies are also staged there locally. Generated
artifacts are ignored by Git.

## Geometry and protections

Both USB modes use 2,887 sectors of 512 bytes. One boot sector, three FAT12
sectors and three root sectors precede 720 clusters of four sectors each.
Root entries start at LBA 4 and data at LBA 7. Restore maps only the first
16 data clusters to the captured target. Other clusters are unavailable,
read as zeros and reject writes. Pack Manager writes LAYOUT.txt locally.
There is no extra device file or writable configuration entry.

| Identity | Legacy | Phase 3 |
|---|---|---|
| FAT label | CPAK2040 | CPAK2040V2 |
| Backup serial | 0x2040 | 0x2045 |
| Restore serial | 0x4000 + index | 0x4500 + index |
| Index | 0–39 | 0–44, folder × 9 + pack, both zero-based |

The serial describes the slot and layout family, not an individual Pico.
Only generation 1 with one-unit packs is supported. The firmware rechecks
layout ownership, USB mode, selected and saved indices, complete coverage
and the captured image buffer before programming. A partial transfer cannot
resume across USB reconfiguration. Explicit ejection blocks further access.
The provisioning target checks sector tails and requires an erased selection
sector before calling the Phase 2 provisioning checks. It cannot write MPKs.

## Measurements and test evidence

| Measurement | Standalone | Provisioning |
|---|---:|---:|
| Firmware bytes | 35,196 | 13,224 |
| ELF file bytes | 71,956 | 40,324 |
| Link map bytes | 301,736 | 232,794 |
| UF2 file bytes | 70,656 | 26,624 |
| ELF flash end, exclusive | 0x1000897C | 0x100033A8 |
| Padded UF2 end, exclusive | 0x10008A00 | 0x10003400 |
| Estimated static RAM with stack reservations | 148,160 | 17,984 |

Both start at 0x10000000. The first reserved sector starts at 0x10095000.
The linker maps and arm-none-eabi-size, nm and objdump confirmed both
images fit. RAM estimates use the BSS end minus 0x20000000 plus two 2 KiB
stack reservations out of 270,336 bytes. Peak stack and heap are unmeasured.
The normal sampler at 0x200075B0 masks interrupts and has no calls during
QSPI sampling. Normal erase/program routines at 0x20008190 and 0x20008210
and provisioning counterparts at 0x20002EA0 and 0x20002F20 use RAM boot2
helpers and ROM operations. Neither image launches core 1.

| Status | Evidence |
|---|---|
| PASS | Legacy, standalone and provisioning builds. No compiler warnings. Legacy output stayed in .build/phase3-legacy |
| PASS | Both host geometries and independent FAT12 traversal, all 45 distinct synthetic images and 720 clusters |
| PASS | All 45 simulated selections, guarded restores, restart readback, malformed and repeated transfers, ejection, reconfiguration, Windows directory traffic and refused provisioning over unexpected data |
| PASS | Windows 40- and 45-pack temporary-file tests, cross-version serial rejection, backup hashes, layout manifest and stale-target rejection |
| PASS | 2026-12-22, user confirmed provisioning pulses and expected first startup. Windows mounted CPAK2040V2 in backup mode. Drive identity and open handle passed. |
| PASS | Independent backup verified 45 files of 32,768 bytes against the device and SHA-256 manifest. All 40 original images matched at offset +5. F01P01 through F01P04 were erased, F01P05 contained six non-FF bytes consistent with old metadata. |
| PASS | User reported successful Pack Manager backup and one-, two-, three- and four-click navigation, including the P09 shortcut. |
| PASS | User confirmed the selected pack persisted across a power cycle. |
| PASS | F01/P09 safety copy matched baseline. Post-restore backup readback matched file_2.mpk byte for byte. All other 44 images matched the pre-restore backup. |
| PASS | Full readback matched file_1.mpk at F01/P01, file_2.mpk at F01/P09, file_3.mpk at F03/P05 and file_5.mpk at both F05/P05 and F05/P09. Only those five images changed. All five safety copies matched the original baseline. |
| OBSERVED | Windows logged disk event 51 on Harddisk2 within 1 to 4 seconds of each safety backup (17:23:54, 17:28:55, 17:32:36, 17:33:57 and 17:35:35 local time). Device attribution and cause remain unconfirmed. |
| PASS | After the final user-reported power cycle, the backup drive passed identity checks. All 45 images were 32,768 bytes. The five restored images matched their source files byte for byte and the other 40 matched the hash-verified baseline. |
| NOT RUN | N64 bus, game compatibility and expanded images. These belong to later phases |

SHA-256 for this local build:

- Standalone UF2 `18045D3B597A03A8D69CDF1287373FF1867A856E1EFB0C1FCEDE4DCB30C936ED`
- Provisioning UF2 `A9B693F1FD9CAE9A4048FE30AE4C1E991F508774CFDDC18F3ED2B5870AA89767`
- Pack Manager EXE `3566241811BB0E3642C304089E4C3DE11CBAD68361544DC7ACF13B43216B422F`
