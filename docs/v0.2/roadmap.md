# CPAK2040 v0.2 — Development phases

[Specification](README.md) · [40-bank baseline results](../test-results.md)

**Phase 1 PASS** — [host results and reproduction](phase-1-results.md).
**Phase 2 PASS** — [navigation, metadata and recovery tests](phase-2-results.md).
**Phase 3 PASS** — [standalone results and Phase 3.1 Windows Event 51 retest](phase-3.md).
**Phases 4 and 4.1 host checks PASS** - [offline tools and tests](phase-4.md).
**Phase 4.2 host checks PASS** - [dual-pane Pack Manager plan and acceptance](phase-4-2.md).
**Phase 4.3 host checks PASS** - [projects, editing sessions and revision history](phase-4-3.md).
**[4.4A](phase-4-4.md)** passed standalone capture and identity checks. [4.4B experimental HID](phase-4-4B.md) passed host simulation. Read-only USB bench checks passed. Single-pack cold-start verification and interactive ten-pack deployment passed.
**[4.5 workspace](phase-4-5.md)** passed offscreen Windows tests. Interactive desktop and device checks remain open.
**[4.6 unified USB](phase-4-6.md)** closed for standalone development on `pack-manager`. Host regressions and standalone checks passed for read-only access, safe eject, automatic and manual reconnect, single-pack and multi-pack pushes with cold-start retention, and file-in-use refusals. Physical interrupted-write recovery and full 45-pack deployment remain deferred. Phase 5 requires an assembled board.
Phases 5–6 are **NOT RUN**. Use the existing standalone firmware and Pack Manager as the
regression baseline. Keep their build artifacts separate from v0.2 builds.
No device operation, release or push is part of Phases 1–2.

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
