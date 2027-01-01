# CPAK2040 v0.2 — Development phases

[Specification](README.md) · [40-bank baseline results](../test-results.md)

[Current handoff](../handoff.md) · [Release build](../release.md) · [User guide](../pack-manager.md)

Phases 1–4 delivered standard geometry, navigation, USB and Pack Manager.
Phase 5 validated standard console saves on development hardware. RC1
hardware acceptance remains open. Phase 6 is next. Earlier phase notes
below record the state at each milestone. Historical artifact paths
now refer to the local ignored archive under `artifacts/archive-pre-1.0/`.

## 1. Geometry and layout model — host only

Build a hardware-independent mapper with five folders, nine units each and
eight configurable units per folder. Keep 32 KiB as the only enabled device
capacity while testing larger layouts in the model.

**Exit checks**

- Enumerate all 45 physical offsets. Verify alignment, unique ownership,
  first and last bytes, folder boundaries and rejected out-of-range inputs.
- Enumerate all 256 possible masks for a folder. Exactly 81 should be valid
  for spans of 1–3 units and 108 for spans of 1–4. Verify both directions
  of every mapping, including the last internal bank of each pack.
- Reject missing first starts, unsupported spans, interior selections and
  writes across P09 or into the next folder. Verify all five P09s are fixed.
- Review the proposed flash map before integrating it. Test ELF and UF2
  rejection at the first reserved sector, including page padding.

## 2. Navigation and persistent configuration — host first

Dispatch completed gestures through the mapper. Separate layout records
from selection persistence. Design explicit first provisioning and recovery
for a device with no trusted layout. No migration utility is required.

| Starting state | Gesture or event | Expected result |
|---|---|---|
| Default F02/P08 | Single, then separate single | F02/P09, then F02/P01 |
| F03 with 3+3+2, P03 | Single | F03/P09, nine fast pulses |
| F05/P09 | Double | F01/P01, one slow pulse |
| F01/P09 | Triple | F05/P01, five slow pulses |
| F04/P02 | Four short | F04/P09 once, no earlier navigation |
| F04/P09 | Four short | Repeat identification, no reload or additional flash write |
| Any | Five or more short, mixed, or three long | No selection, USB entry or confirmation |
| Dirty F02/P03 | Four short, more writes | Stay busy on P03 until safely committed, then P09 |
| Valid layout, bad selection | Restart | F01/P01 without touching pack data |
| No trustworthy layout | Restart | Block normal writes and offer explicit recovery |

Repeat with bounce, timing boundaries, rollover, held subsequent presses,
queue overflow, interrupted layout programming, stale generations and
rapid feedback replacement. Verify both long-press commands remain distinct.

## 3. Standalone 45-pack firmware and Windows utility

Generate a new, clearly named standalone build with core 1 parked. Start
with 45 standard images. Update device recognition, file enumeration,
serial-to-target validation, backup manifests and restore size checks
together. Prevent a 40-bank tool from guessing v0.2 ownership.

**Exit checks**

- At 512 bytes per sector and four sectors per cluster, the MPKs alone
  require 2,880 data sectors and 720 clusters. A single FAT12 copy needs
  three sectors. The label plus 45 files need at least three root sectors.
  Include any on-volume manifest in the final capacity calculation.
- Independently parse FAT12, verify every chain and hash, and test all
  restore destinations against distinct patterns. Cover malformed, partial,
  repeated and reordered writes, Windows directory traffic, eject and reset.
- Measure the ELF, UF2, map and SRAM. Audit BOOTSEL and flash paths again.
  After separate approval, test the standalone Pico with disposable images.
  Back up all 45, restore P09 and edge slots, power cycle when idle, then
  verify every file. Record any Windows disk errors alongside readback.

## 4. Offline save management and planning

Can proceed while the PCBs are pending. Use known-good formatted images
and deliberately damaged copies. Parse directories, allocation chains,
backup tables and note identifiers. Preserve original files.

**Exit checks:** round-trip individual notes byte for byte. Reject unsafe
chains and duplicate identities. Test page and note limits independently.
Prove consolidation proposals respect P09, folder boundaries, locked
packs, compatibility and headroom. Preview unplaceable saves explicitly.
No live layout changes are required for this phase.

## 4.6. Unified USB

One deliberate long hold opens a read-only volume containing 45 MPKs,
DEVICE.BIN and FLASH.BIN alongside HID for confirmed writes. This replaces
the mode-switching proposal. Follow the [4.6 progress tracker](phase-4-6.md)
for volume design, firmware, Pack Manager, reconnect and bench acceptance.
Use the [4.6 setup guide](new-pico.md) for new boards. The [4.4B procedure](new-pico-4-4B.md) remains available for older firmware.

## 4.7. Pack Manager device workflows

[Development build and acceptance checklist](phase-4-7.md). Keep the 4.6
firmware. Validate automatic comparison, local replacement, clone for another
Pico and the physical write review on Windows before closing this phase.

## 4.8. Offline layout management

[Offline layout development and tests](phase-4-8.md) cover local layouts,
experimental multi-bank filesystems, reversible merges and splits, note
consolidation and revision history. This work runs independently of Phase 5.
Standard projects remain compatible with 4.6. Expanded projects are offline
only. Physical layout updates and game validation remain in Phase 6.

## 4.9. New Pico setup and reference

[Guided setup and bench checks](phase-4-9.md) cover embedded firmware,
explicit transfer approval, a verified backup project, optional formatting
and the offline LED guide. Fresh-board validation remains open.

## 5. Standard N64 bus and save integrity — assembled board required

[Phase 5A bench results](phase-5a.md) record continuity passes on both
assemblies and Quake II recognition with the Nintendo Pak. Bus timing
measurements remain open.

The [5A.2 passive recorder](phase-5a2-recorder.md) captured Quake II startup.
The [5A.3 prompt recorder](phase-5a3.md) captured a selected Repair write.
The [5B volatile SRAM candidate](phase-5b.md) passed host replay.
Use the [5B.1 two-Pico wiring test](phase-5b1.md) before active fixture tests.
Track the [5B.2 SRAM sweeps and timing observations](phase-5b2.md) separately.
The [5B.3 fixture stress and timing tests](phase-5b3.md) passed at 984 ns
and identified narrower pulse failures and a turnaround limit.
The [5B.4 calibration](phase-5b4.md) reproduced the 768 ns D0 failure
with the emulator deselected. Keep the 1016 ns fixture check.
Independent electrical timing validation remains open.
The [5C.1 volatile activity build](phase-5c1.md) passed host checks,
Quake II prompt replay and two-Pico memory regression. The 768 ns
turnaround check still stops before writing.
The [5C.2 Quake II trial](phase-5c2.md) passed recognition, creation,
update and both loads on the assembled original in one powered session.
Deletion restored all 123 free pages. The recreated save cleared on
cold start as expected. Phase 5C.2 functional testing is complete.
The [5C.3 isolated persistence build](phase-5c3.md) passed host tests
and USB preflight on the assembled original. The three-page Quake II
note survived a cold start. Automatic and manual loads passed, and USB
status confirmed a valid image. Overwrite and deletion each survived a
separate cold start. Phase 5C.3 single-Pak functional testing is complete.
The [5C.4 console and USB build](phase-5c4.md) passed host checks and
physical USB readback. All 45 packs and selection matched the pre-probe
backup. Quake II save and cold load passed on F01P01. Pack Manager's
parser confirmed the three-page note and every byte outside F01P01
remained unchanged. [5C.5 live navigation](phase-5c5.md) passed host
checks. The tester reported that console switching failed. Investigate
bus idle qualification. [5C.5B diagnostics](phase-5c5b.md) passed host
checks and USB readback. The one-tap report confirmed a stalled offer
with only all-low control samples. A later run switched after about
30 seconds near the Rumble Pak prompt and retained F03P01 on reboot.
[5C.5C stable all-low qualification](phase-5c5c.md) passed host tests
and two Quake II menu switches. USB confirmed F03P04 with all 45 Paks
unchanged. Quake II save isolation passed on F03P04 and F03P05 with a
reboot between saves. Quake II loaded Stereo OFF after live cross-folder
navigation to F03P04. Same-session saving to F03P05 and cold retention
passed. Only three bytes in that Pak changed. Electrical timing,
physical recovery and rollback remain open.

### 5C.6 multi-game compatibility on 5C.5C

PASS tester reported saves, loads, power cycles and reading the note list
from multiple Start-at-boot Pak managers. PASS USB on E66540F0A3599F2B.
Two full reads agreed with CRC32 7781BCC6. All 45 MPK views matched flash.
Only F03P05 changed against the 0E0D40D9 capture. Its original Quake II
payload was unchanged. Both allocation copies and their checksum passed.
Six disjoint chains occupy 65 pages with 58 free and no orphan pages.
Capture saved locally as `.build/5c6-games-7781bcc6.bin`.

| Game | Note ID | Pages |
| --- | --- | ---: |
| Quake II | NQ2E52 | 3 |
| Turok Dinosaur Hunter | NTUE51 | 16 |
| Extreme-G | NEGE51 | 9 |
| Gauntlet Legends | NGXE5D | 4 |
| Tony Hawk's Pro Skater 2 | NTQE52 | 27 |
| Wipeout 64 | NWPE5D | 6 |

The TUROK LVL 1 note matches the original Turok per the
[cartridge code list](https://gameverifying.com/wiki/cart-based-systems/n64).
Turok 2 (NT2E) remains unconfirmed. Same-session switching in the five
additional titles was not reported.

### 5C.7 assembled clone

[Clone C1](phase-5c7.md) passed host tests, firmware transfer and USB
readback with F01P02 selected and all 45 Paks unchanged.
First console startup failed with a repair prompt and no LED. Normal
USB startup was intermittent. Console testing paused for diagnosis.
5C.7A USB-only diagnostics passed four serial reports at 125 MHz.
Five USB cold starts also passed by LED observation. The cause of the
intermittent 5C.7 failure remains open.
5C.7B passed host checks, initial USB readback and five USB cold starts
by LED observation at 250 MHz with 31.25 MHz steady flash. Full firmware
5C.7C passed initial USB startup and readback at these clocks but only
2/5 USB cold starts succeeded. Repeat readback passed. Console testing
resumed with 5C.7E. Reversed fixture benchmarks remain pending.
5C.7D archived Test A passed 10/10 USB cold starts and two full reads
on C1. 5C.7E adds a 650 ms pre-clock delay to the full firmware.
Host tests and transfer passed. USB startup failed on attempt six with
the first cable and passed 10/10 with a replacement. Both flash reads
and all 45 MPKs passed. Quake II detected C1 and saved and loaded.
USB confirmed three-page notes on F01P02 and F01P03 with 43 other
Paks unchanged. Tester confirmed live switching and cold loads across
three games. PASS Pak isolation on 5C.7E. The tester confirmed the
F01P03 THPS2 save was intentional. Only F01P03, F01P04 and F01P09
changed in the second run. C1 remains experimental due to mixed USB
startup results. The original non-W Pico remains recommended.

Measure the original GPIO loop and address/control signals before enabling
a replacement. Confirm connector pin 19 to GPIO26 continuity and observe
A15, /OE and /WE during real accesses. Keep the existing PCB and clock.
Define a bounded handoff, snapshot ownership and memory ordering. Audit
GPIO25, interrupts and both cores during BOOTSEL and flash operations.

**Exit checks:** demonstrate stock 32 KiB timing and gameplay first. Inject
writes during staging, snapshot and commit. Verify that no navigation,
including four clicks, loses or redirects data. Validate reboot retention,
safe reselection and all-bank readback with USB and controller power isolated.
Stop if timing cannot be demonstrated safely.

## 6. Expanded packs and protected layout editing

Start with one 64 KiB pack. Test the game-controlled bank selector inside
one logical image. Add protected configuration updates only after reviewing
the protocol, backup requirements, interrupted-update recovery and explicit
confirmation flow. A game command must never change folder or pack.

**Exit checks:** verify formatting, expected free pages, saves spanning
internal banks, automatic switching, P09 fallback, USB image size and
readback isolation. Record each game's results separately. Include a
compatibility-sensitive title such as Doom 64. Validate 96 KiB next.
Only enable 128 KiB after a separate RAM, timing and data-integrity review.
Keep unsupported sizes disabled in both firmware and Pack Manager.

## Evidence for every phase

Record the revision, commands, changed files, build artifacts, warnings,
test inputs and results. Use **PASS**, **FAIL**, **BLOCKED** or **NOT RUN**.
Keep simulated, standalone and console evidence separate. Document open
risks before advancing to the next hardware-dependent step.
