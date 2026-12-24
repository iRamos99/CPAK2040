# Phase 4.4B experimental HID deployment

December 23, 2026. Based on 1c0a688. This first step of the
[deployment plan](projects.md) uses unchanged 4.4A firmware.

Build with `./tools/windows/build.ps1 -V02 -SideBySide` and run
`artifacts/CPAK2040-Pack-Manager-v02-45-phase4.4B-dev.exe`.
Open a saved paired project. With a standalone maintenance Pico connected,
choose **Maintenance...** then **Preview push**. Each run stores a fresh
private recovery copy under %LOCALAPPDATA%\CPAK2040\Captures. Keep these
files private. No transfer to the device occurs.

Review the project revision, board, physical selection, backup path and
changes. A second read must match every captured byte. Only differences
confined to the project since the last verified revision qualify. A locked
target, device change, conflict or unknown baseline blocks the entire batch.
Use Pull to review device changes before saving locally. An unpaired new
project needs explicit initialization policy before deployment. An erased
image alone never authorizes overwriting a card.

The simulator applies one ordered 32 KiB image at a time to private memory.
It checks payload hashes, immediate readback, unchanged non-pack bytes and
all 45 final hashes. Success leaves pairing and common revision untouched.
A new preview starts from scratch. No simulation result grants write access.

## Evidence

- PASS on the connected Pico for two read-only captures and comparison with
  all 45 original images. The compiled preview engine against the saved
  capture and Pico Test 4.4A.1 revision ea79388e proposed only F05P05,
  preserved F05P09 selection and verified the simulated result.
- PASS for zero, one and 45 changes, device and conflicting edits, wrong
  identity, stale revision, malformed payload, duplicate commands, simulated
  erase/program/verify interruption, corrupted readback and skipped-pack
  drift. Windows regression tests and seven emulator bundles passed.
- NOT RUN for interactive preview, physical deployment and N64 hardware.

## Approved transport design

Keep three holds and the read-only maintenance disk. Add a separate USB
HID interface for framed commands only in maintenance. Keep legacy
selected-pack restore separate. Bind a one-use session to the board,
layout, captured contents, saved revision and approved target hashes.
Require explicit confirmation after preflight. Reject replay or reconnect.
The existing 4.4A report cannot distinguish a byte-identical reconnect.

Before bench writes, test protocol parsing, scratch and redundant journal
storage with linker guards, power loss and recovery. An incomplete transaction
must prevent normal use until resolved. Never borrow P09. Require fresh
full-device readback before advancing the baseline. Host simulation does
not establish physical flash safety or whole-card atomicity.

## Experimental build and bench procedure

The default build keeps 4.4A. The opt-in build reserves 0x8B000 through
0x94FFF. Check the previous raw backup for unrelated data in this range
before installation. The test Pico had FF throughout. Never provision,
downgrade or flash another UF2 during recovery.

~~~powershell
cmake -S code -B .build/phase44b -G Ninja -DCPAK_V02=ON -DCPAK_BATCH=ON -DPICO_BOARD=pico
cmake --build .build/phase44b
& ./tools/windows/build.ps1 -V02 -SideBySide
python tests/run.py .build/phase44b/CPAK2040-v02-45-standalone-dev.elf --batch
~~~

Build the Windows tests first to generate the current C# frames for the C
integration test. The archived UF2 is CPAK2040-v02-45-phase4.4B-dev.uf2.
The standalone Pico must stay disconnected from the controller.

1. After separate installation approval, confirm the maintenance volume,
   composite HID interface and board ID. Read twice, compare the original
   45 packs and selection, then exercise Preview push. Stop before writing.
2. Only after separate bench write approval, open the paired saved project,
   choose Push and review the fresh recovery folder, board, revision and
   targets. Cancel is the default. Capture and review again if anything changed.
   The manager takes the disk offline at arm. Keep USB connected throughout.
3. After firmware completion, reconnect normally and enter maintenance again.
   Use Verify project for a fresh full capture and independent byte comparison
   of all packs. Check physical selection and Windows disk events separately.
   A successful HID response alone never advances the common revision.
4. On an interrupted transfer, keep the pre-write capture. After reconnect
   the Pico enters maintenance automatically if journal bytes remain. Open
   the original saved revision and use Push to review a resume. A new capture
   of partial progress cannot replace the original recovery copy. If neither
   journal is valid, replicas disagree, or the original revision is unavailable,
   stop. There is no automatic raw restore or journal reset. A torn first
   journal creation or last erase may require manual recovery.

### Protocol and limits

Maintenance uses CAFE/4006, interface 1, vendor HID feature reports without
a report ID. Windows prefixes a zero byte. Ordinary disks retain CAFE/4002.
The 64-byte hello carries HID1, pending flag at 4, a fresh 64-bit session at
8, board ID at 16 and captured flash CRC at 24. Request fields are operation,
pack, length, reserved zero, little-endian sequence at 4, session at 8,
up to 44 bytes at 16 and CRC-32 over bytes 0..59 at 60. Replies echo the
operation, sequence and session, with next index at 1. Error 255 aborts.
Commands 1..5 upload the plan, arm against raw CRC, stage data, commit one
unit and finish. Invalid sequences invalidate the session.

The 256-byte CPB1 plan carries board ID, project ID, target mask, selection,
generation, 45 image CRCs, saved revision ID and a record CRC. The manager
checks saved SHA-256 manifests and whole-image equality. CRCs detect transfer
errors. HID is unauthenticated. Only connect to a trusted host. A local program
could bypass the manager confirmation while maintenance is active.

Two sectors at 0x93000 and 0x94000 hold duplicate plans before the first
pack write. A verified 32 KiB staging copy at 0x8B000 precedes each target.
The scratch area retains the last staged image. Progress is inferred from
pack checksums. Resume requires the matching plan and skips matching packs.
The firmware rechecks all 45 CRCs before clearing the journal. An interruption
can leave mixed revisions. The implementation does not guarantee atomicity.
Projects without a common baseline still require a separate initialization
decision. The legacy selected-pack restore retains its original behavior.

### Results on 1c0a688 plus working changes

- PASS for legacy, standard and HID builds. HID ELF ends at 0x1000A9AC,
  43,436 bytes. The 87,040-byte UF2 ends at 0x1000AA00 exclusive, below
  0x1008B000. Estimated SRAM including two 2 KiB stacks is 189,752 of
  270,336 bytes. BOOTSEL, erase/program and batch parser mapped to SRAM.
- PASS for Windows frames through the C parser, corrupted journal rejection,
  interrupted pack programming, one missing replica, resume and exact 45-pack
  comparison. Host tests also cover a partially applied Windows recovery plan.
- PASS on December 23 after approved firmware installation. Windows mounted
  CPAK44READ and Pack Manager read two identical HID1 feature reports.
  Verified session, board ID, raw CRC, all UF2 pages and unchanged bytes
  from 0x8B000 through the end of flash. Both captures matched all 45
  pre-update images. F05P09 remained selected. Preview identified only
  F05P05 for revision ea79388e. No HID write commands were sent.
- PASS on December 23 for the first approved physical delta. The Pack Manager
  sender wrote only F05P05 from revision ea79388e over HID. After a normal
  power cycle the operator confirmed F05P09. Two independent maintenance
  reads matched all 45 saved images. Compared with the pre-write capture,
  the other 44 packs, firmware, layout and selection were unchanged. Both
  journal sectors were erased. No new Windows Disk Event 51 appeared.
  Recorded the common revision and confirmed a zero-write preview.
- NOT RUN for throughput measurement, interrupted physical writes and N64 operation.

### Operator preview and physical deployment, revision 1f3045d4

PASS for the interactive preview of 10 replacements (320 KiB), 35 unchanged
packs and 45 simulated matches. The saved raw capture passed CRC and matched
the previous post-deployment flash byte for byte. F02P02, F03P09 and F04P03
were erased (all FF). The operator formatted them and added 3, 1 and 3 notes.
Seven unreadable images would become formatted empty packs, including the
active F05P09. Keeping its selection still replaces its contents.

PASS for interactive Push and Verify project. The operator reported 45 equal
and zero different. Independent comparison of the preview and verified raw
captures confirmed exactly the ten planned changes and 35 byte-identical
packs. The parser confirmed seven formatted empty packs and note counts of
3, 1 and 3 as planned. F05P09 stayed selected. Firmware and metadata were
unchanged, the journal cleared and no new Windows Disk Event 51 appeared.

The UI label Capture format 4.4A identifies the snapshot schema. The 4.4B
firmware retains that schema.

Blank currently means unformatted. Empty has a valid filesystem
and accepts notes. Consider offering explicit format-and-transfer as one
undoable action for erased destinations only. Never silently format a pack.
