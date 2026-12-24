# Phase 4.6 — Unified USB

**Decision accepted December 24, 2026.** Track work on `pack-manager`.
Baseline `d47ad16` contains Phase 4.5. The [roadmap](roadmap.md) links here
for implementation and test evidence. This replaces the proposed timed
three-mode selector and the app-controlled mode switcher.

**Closed for standalone development on December 24, 2026.** Use the
[4.6 setup guide](new-pico.md) for new boards and the [historical 4.4B
guide](new-pico-4-4B.md) for older firmware. Physical interruption testing
is deferred. N64 integration starts in Phase 5.

## Progress

| Milestone | Status | Coverage and limitations |
| --- | --- | --- |
| Architecture and scope | ACCEPTED | One USB session, read-only disk and HID writes |
| 4.6A — Volume and device contract | PASS (host only) | Independent FAT walk, mapping and rejection tests |
| 4.6B — Firmware and BOOTSEL | PASS (host only) | Gesture tests, USB callbacks, build and memory report |
| 4.6C — Pack Manager | PASS (host only) | Detection, backup, restore and project regression tests |
| 4.6D — Reconnect and verification | PASS (host only) | Failure simulations and fresh-session checks |
| 4.6E — Standalone bench | PASS (read-only, pushes, automatic and manual reconnect, cold starts and file-in-use refusals) | Interrupted-batch recovery simulated only |

The dated results below distinguish automated coverage from hardware tests.

## User workflow

1. With the controller disconnected, start the standalone Pico normally.
   One to four short clicks retain next pack, next folder, previous folder
   and P09. A single deliberate long hold enters USB on release. The development build gives one blink at two seconds from debounced press. Continuing to hold
   never selects a different operation. No long-hold ladder or mode menu.
2. Explorer shows one read-only drive. Copy individual MPKs or the whole
   collection without Pack Manager. No writable MEMPAK.MPK volume appears.
3. Pack Manager identifies the same board, captures its contents and offers
   project backup, pairing, Pull, Preview push, Push, Verify and individual
   MPK restore. Local Save remains independent of deployment.
4. Review the exact targets and recovery location before confirming any
   physical change. Preserve the selected physical pack even when replacing
   its contents. Refresh the USB session and verify the entire result.

## 4.6A — Define the read-only volume

Use one composite MSC + HID device. Assign the unified volume a distinct
identity and versioned capabilities. Freeze the label, serial, descriptor
and report fields in shared test vectors before integrating Windows detection.
Keep the stable board ID independent of drive letter and session identity.
A read-only filesystem does not restrict access to the separate HID channel.
Use a trusted PC. The raw image contains private saves and firmware.

| Root files | Count | Bytes per file | Proposed FAT12 clusters |
| --- | ---: | ---: | --- |
| F01P01.MPK through F05P09.MPK | 45 | 32,768 | 2–721, 16 per pack |
| DEVICE.BIN | 1 | 64 | 722 |
| FLASH.BIN | 1 | 2,097,152 | 723–1746 |

First-pass geometry uses 512-byte sectors, four sectors per cluster, one
reserved sector, one six-sector FAT and three root sectors. The label and
47 files fill all 48 root entries. There are 1,745 data clusters, 6,980 data
sectors and 6,990 sectors total. The data region begins at LBA 10. Recompute
if the file list changes. Derive the header buffer size in `code/volume.h`
from this geometry. The existing seven-sector backup header is too small.

Use disjoint FAT chains. The MPK sectors and corresponding FLASH.BIN slices
read the same physical bytes through checked mappings. Zero unused report
padding. Keep the existing 45-unit layout, P09 rules, selection, scratch and
journal offsets. No additional on-flash copy or re-provisioning is planned.

Test with 45 distinct patterns, independent FAT parsing and report checksums.
Compare every MPK with its raw image slice. Cover first/last sectors, offsets,
short reads, malformed requests, eject, reset, and refusal of every MSC write.
Check BPB and TinyUSB capacity agreement. Reject writes before any flash or
staging side effects.

## 4.6B — Integrate firmware

Replace the v0.2 USB dispatch with a single entry point. Retire the dedicated
backup and writable restore personalities in the unified target. Preserve
the existing 40-pack target and earlier artifacts for regression testing.
Choose and document exact tap, hold and release boundaries before coding.
Test bounce, timer wrap, mixed groups, a held button during startup, and
busy LED priority. Preserve pending-save safety, settled selection and the
ROM BOOTSEL bootloader.

Validate mirrored layout, identity and recovery state before normal use.
During interrupted-batch recovery restrict actions to capture and verified
recovery. Never present a partially applied batch as a verified project.
Recheck ELF, map, UF2 and SRAM including the larger header, flash routines
and BOOTSEL sampler. Keep programmed bytes below flash offset 0x8B000.
No changes to controller wiring, bus timing or larger logical packs.

## 4.6C — Consolidate Pack Manager operations

- Detect capabilities and enable a single Device menu. Disable unsupported
  actions when offline, ambiguous, stale or in recovery. Keep existing
  firmware detection separate. Unknown devices cannot receive writes.
- Verify raw capture, report, all 45 file views and board identity together.
  Preserve Backup as project and the last verified common revision. Keep
  exact captures of erased and damaged packs. Format only on explicit request.
- Add individual MPK restore to a named target through the protected HID
  batch path. Stage exactly 32 KiB locally, honor locks, check the target's
  previous hash, and show the destination, replacement and recovery path.
  Never include unrelated pending edits. Block unresolved conflicts. Verify
  the other 44 against the pre-write capture. Advance a project baseline only
  when its complete saved state matches the card.
- Keep mandatory pre-write backup, local reconciliation, fresh preflight,
  explicit confirmation, session binding and interruption recovery for every
  write. Test no-op, one, ten and 45 changes, wrong board, disconnect,
  insufficient disk space, duplicate frames and unexpected device changes.

## 4.6D — Refresh the same USB session type after writes

The goal is automatic readback without unplugging. Before arming, close app
file handles and validate exclusive access to the volume. If Explorer or
another process prevents safe removal, stop before programming and explain
how to retry. Firmware must independently refuse conflicting operations.
Quiesce MSC before changing flash and preserve the HID completion response.

Prototype a controlled USB detach and re-enumeration of the same unified
device after completion. Require the same board ID, a new session and a
fresh report. Reject cached views, stale authorization or a changed device.
Capture again, compare all 45 images, layout, selection and cleared journal.
Only then record success. On timeout or disagreement report verification
pending, retain the recovery copy and offer manual reconnect. Never replay
a write automatically. A software reconnect cannot prove cold-start retention.

## 4.6E — Standalone acceptance

1. Obtain a verified pre-update backup and explicit firmware installation
   approval. Use disposable data and a standalone Pico. Physical pack writes
   require separate authorization.
2. Check startup, all navigation gestures, one-hold entry, Explorer read-only
   behavior, all 47 files, HID identity, repeated captures and clean eject.
3. The toolbar's **Push to device** opens Maintenance. Choose **Push** there
   to review and confirm the write. Exercise individual and multi-pack restore, including P09, unchanged
   targets and a selected pack. Verify automatic reconnect, manual fallback,
   file-in-use refusal and Windows disk events including Event 51.
4. Record cold-start selection and byte comparisons. Simulate failures first.
   Keep destructive power-loss testing separate and explicitly approved.
5. Publish the validated gesture, build names and onboarding steps in the
   active guides. Retain historical instructions for old firmware. Phase 5
   N64 bus testing remains separate.

## Results log

- 2026-12-24 — Design accepted on `pack-manager`. Geometry estimated from
  the existing firmware. Initial design record.

### Build and regression commands

Use the configured [Windows environment](../development.md).
Build the manager first to generate the batch frame fixture.

~~~powershell
cmake -S code -B .build/phase46 -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_UNIFIED=ON
cmake --build .build/phase46
& ./tools/windows/build.ps1 -Studio
python tests/run.py .build/phase46/CPAK2040-v02-45-phase4.6-dev.elf --batch
& ./.build/OfflineTests.exe --emulators .build/phase41
~~~

The emulator check uses local fixtures. Artifacts are CPAK2040-v02-45-phase4.6-dev.uf2
and CPAK2040-Pack-Manager-v02-45-phase4.6.0.exe. The opt-in firmware enables
HID batch support. Regression builds passed for 40 packs, 45 packs and 4.4B.

### December 24, 2026 - development candidate

- **4.6A PASS on host.** Independent FAT walk, 45 distinct images, raw views,
  all 6,990 sector write refusals, padding, bounds and eject. FAT label
  CPAK46USB, serial 0x4601, USB serial suffix U, CAFE/4006 composite interface.
  DEVICE.BIN keeps the 64-byte 4.4A field layout with magic CPAK46U1,
  capability bits 1+2+4 for snapshot, MPK views and HID, and a nonzero
  HID session at bytes 48-55. Mount finalizes the session and report CRC.
- **4.6B PASS on host.** Tap under 350 ms, cancel through 1,999 ms, USB at
  2,000 ms or longer. Release then wait 350 ms for grouping. One 120 ms cue.
  Mixed groups rejected. Release BOOTSEL at startup before use.
  ELF footprint 42,164 bytes, 84,480-byte UF2 at [0x10000000,0x1000A500),
  below 0x1008B000. Estimated SRAM 190,028 of 270,336 bytes including two
  2 KiB stacks. BOOTSEL at 0x20008EE0 masks interrupts without calls.
  Erase/program at 0x20008FB8 and 0x20009038.
- **4.6C PASS on host.** Tested reports, divergent file views, isolation,
  conflicts, UI menu states and seven emulator bundles. **Device** → **Manage
  device** opens shared tools. For Restore one MPK, verify the paired project
  first, select the left matrix target and choose a different local 32 KiB
  MPK. The manager requires a clean matching baseline. Review and save locally,
  then confirm the physical write separately. Canceling the second step keeps
  the saved local revision. The device write refuses any additional delta.
- **4.6D PASS for simulation only.** Actual HID callbacks with fake flash
  refused arming during a read and completed a 45-image transfer. One second
  after the final reply request the firmware detaches and schedules a 600 ms
  watchdog restart. A one-use scratch flag requests USB after layout checks.
  Pack Manager requests an exclusive volume lock before sending. Tests
  rejected stale sessions, board changes, journal residue, firmware,
  metadata and pack drift. Verification requires fresh HID and disk evidence.
  If verification remains pending, reconnect manually, enter unified USB and
  verify. Never automatically repeat a write.
- **4.6E writes NOT RUN.** Windows volume locking, automatic reconnect,
  Explorer caching, Event 51 after writes and cold-start retention still need bench checks.

### December 24, 2026 - 4.6E standalone installation

- PASS after verified pre-update backup and explicit installation approval.
  One hold mounted CPAK46USB on Windows with 47 files. Pack Manager confirmed
  read-only media, matching HID and disk session, board identity and two
  identical full captures. Independent readback matched all 165 programmed
  UF2 pages and all 45 MPKs against the pre-update backup. The reservation
  from 0x8B000 onward was unchanged, including layout and F05P09 selection.
  No new Windows Disk Event 51 appeared during these checks.
- PASS in manual Pack Manager testing. Verify project reported all 45 packs
  unchanged and Preview push proposed no writes.
- PASS in Preview push for revision `c4d4940b`. Adding DOOM 64 to F01P02
  proposed one 32 KiB replacement, 44 unchanged packs and retention of
  F05P09. All 45 simulated packs verified. No physical write was attempted.
- NOT RUN for 4.6 physical pack writes, volume locking, post-write reconnect,
  recovery and cold-start verification. No provisioning or pack writes during
  installation. Obtain separate approval before a physical deployment.

### December 24, 2026 - Single-pack push

- PASS. Tester confirmed Push from Maintenance completed and CPAK46USB
  returned automatically. Only F01P02 changed compared with the pre-push
  capture. Its directory contains DOOM 64. All 45 live MPKs matched both
  the post-push capture and their raw FLASH.BIN ranges. F05P09 remained
  selected. No new Windows Disk Event 51 appeared.
- NOT RUN for cold-start retention, multi-pack push and file-in-use refusal.

### December 24, 2026 - Cold start after single-pack push

- PASS. Startup indicated F05P09. Verify project reported 45 equal and
  zero different on E66540F0A3599F2B. All 45 live MPKs matched the raw
  flash ranges and both captures (005540-9b2cbe and 005848-3606b1).

### December 24, 2026 - Pack Manager safe removal

- **Device → Safely eject Pico** is available for one idle unified Pico
  without requiring a project. Close Maintenance first. The app checks
  the disk, HID session and recovery journal, closes its handles and asks
  Windows to remove the composite USB device by board serial. It never
  forces a dismount. Keep the cable connected until success is confirmed.
- PASS for the Studio build and automated menu, identity, pending recovery
  and simulated Windows refusal tests. Read-only target resolution passed
  against E66540F0A3599F2B. This check did not request removal.
- PASS on Windows hardware. Tester saw the safe removal confirmation and
  Offline status. After reconnect, the same board reported a fresh session,
  F05P09 selected and no pending batch. All 45 MPKs and the complete flash
  matched capture 005848-3606b1 byte for byte.

### December 24, 2026 - Multi-pack preview

- PASS for revision `b2dfaa8f`. Preview proposed DOOM 64 on F01P01,
  FIGHTING FORCE on F03P05 and ABC0.A on active F05P09. All 45 simulated
  packs verified with 96 KiB changed and 42 packs untouched.
- Recovery capture 010907-164449 matched 005848-3606b1 across all 45 MPKs
  and the full 2 MiB flash.

### December 24, 2026 - Multi-pack push

- PASS. Verify project reported 45 equal, zero different. Live flash and
  all 45 MPKs matched capture 011022-e5f897. Only F01P01, F03P05 and
  F05P09 changed versus 010907-164449, with the three expected notes.
- F05P09 remained selected. Outside pack storage only the first scratch
  sector changed. The scratch image matched F05P09 and the journal was
  clear. No new Windows Disk Event 51.

### December 24, 2026 - Multi-pack cold start

- PASS. Safe eject succeeded and startup indicated F05P09. Verify project
  reported 45 equal and zero different. Board E66540F0A3599F2B started a
  fresh USB session with F05P09 selected and a clear recovery journal.
  All 45 live MPKs and the full 2 MiB flash matched both 011022-e5f897
  and 011343-e8c69a byte for byte. No new Windows Disk Event 51.

### December 24, 2026 - File-in-use refusals

- PASS. With an MPK open in editors, Windows refused safe eject (status
  0x17, veto 6). Pack Manager displayed the refusal and stayed connected.
- PASS for the push prerequisite. With an explicit read handle open on
  F01P05.MPK, the production Unified.Lock call failed with Windows error 5.
  The test stopped at the lock and sent no batch. Full flash still matched
  011343-e8c69a. No end-to-end push was attempted during this test.

### December 24, 2026 - Manual fallback, same-session check

- PASS. Invoked the built manager's Unified.Reconnect directly with the
  live Pico and Test Pico 01 (zero differences). With no USB restart, the
  unchanged session timed out and returned verification pending with
  instructions to reconnect, verify and never repeat the push. No batch
  was sent. This exercises the timeout independently of a physical write.
- PASS after manual reconnect. Capture 013444-d72abe matched the live
  device report. Board E66540F0A3599F2B had a fresh session, F05P09
  selected and a clear journal. Verify project reported 45 equal. All
  live MPKs and the full 2 MiB flash matched both 011343-e8c69a and
  013444-d72abe. No physical write was interrupted.

### December 24, 2026 - Closeout

- PASS on the working tree based on `42f7a6a`. Rebuilt the configured
  phase46 target and ran the Studio build, seven emulator fixtures and
  the full host suite with the regenerated batch fixture as listed above.
  The offscreen UI test expanded and collapsed the Windows eject details.
  The simpler message was tested with simulated vetoes. The physical
  refusal test used the earlier 4.6 dev UI.
- The 4.6.0 manager is a desktop-only update. The runtime UF2 still matches
  the tested image. SHA-256 for the UF2 is
  `179AC383E13638FA449126CAEC63F8ABB07B5F13CD2630A54F1BC5CEF302D7EE`.
- NOT RUN on physical hardware: a full 45-pack initialization, the separate
  Restore one MPK dialog workflow, or an interrupted write. The single-pack
  bench result used project Push. Retain these checks for a disposable board.
  Power-loss testing requires separate approval. No N64 bus claims.
