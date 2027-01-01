# CPAK2040 v0.2 — Configurable Controller Paks

This is the internal layout specification for the [1.0 release candidate](../release.md).
Read the [handoff](../handoff.md) for current results and the
[Pack Manager guide](../pack-manager.md) for setup. The console runtime
accepts 45 independent standard Paks. Expanded layouts remain offline.
See the [roadmap](roadmap.md) for the Phase 6 gates.

## What the player gets

Each of five folders has nine 32 KiB storage units. [Pack Manager](../pack-manager.md)
can group the first eight into larger packs in offline projects. Firmware
still uses nine independent images per folder. **P09 always remains a separate, writable
32 KiB pack.** If a game has trouble with an expanded pack, four short clicks
select the current folder's P09. This selects a different save image. It never
splits an expanded pack or transfers a save between filesystems.

The default layout exposes 45 independent standard packs. The board, original
non-W Pico, GPIO25 LED and BOOTSEL button stay unchanged. No extra mode,
display or wiring is planned.

| Completed BOOTSEL gesture | Result | LED after success |
|---|---|---|
| One short | Next available logical pack, including P09, then wrap to P01 | Fast pack number |
| Two short | Next folder, F05 wraps to F01, select P01 | Slow folder number |
| Three short | Previous folder, F01 wraps to F05, select P01 | Slow folder number |
| Four short | Select P09 in this folder | Nine fast pulses |
| Five or more short, repeated holds or mixed presses in one group | Ignore the group | No navigation |
| One hold for at least two seconds | Release for unified USB | One short cue at two seconds |

In the host model, four clicks on P09 identify it again without a
reload or metadata write. Busy indication takes priority. Finish the entire
gesture before dispatch, including waiting after the fourth release so a
fifth press can invalidate it. Never emit intermediate actions.

Debounce both edges for 25 ms. Group presses for 350 ms after release.
A tap lasts less than 350 ms. Holds from 350 ms to just under two seconds
invalidate the group. A new press starting before expiry holds the group
open. At expiry it starts a new group. Use wrap-safe monotonic timing.
Fast pulses are 120 ms on/off and slow pulses are 300 ms on/off. At startup
show the saved folder, 600 ms dark, then the logical pack. Replace stale
feedback with the most recent successful selection. A solid save LED wins.

## How storage maps to navigation

A **physical unit** is 32,768 bytes of flash. A **logical pack** owns one
or more consecutive units and has one filesystem and one raw MPK image.
An **internal bank** is the 32 KiB window the game selects inside that image.
Game commands never change the player's folder or logical pack.

Number configurable packs P01 onward in physical order, skipping unused
logical numbers before P09. Each layout must cover units 1–8 exactly once,
without gaps, overlaps or crossing a folder boundary. Unit 9 is always P09.

| Example layout of units 1–8 in KiB | Single-click cycle | Total including P09 |
|---|---|---:|
| 8 × 32 | P01 → … → P08 → P09 → P01 | 288 KiB |
| 4 × 64 | P01 → P02 → P03 → P04 → P09 → P01 | 288 KiB |
| 96 + 96 + 64 | P01 → P02 → P03 → P09 → P01 | 288 KiB |
| 128 + 128, conditional | P01 → P02 → P09 → P01 | 288 KiB |

For example, F03 with 96 + 96 + 64 maps P01 to units 1–3, P02 to 4–6,
P03 to 7–8 and P09 to 9. F03/P02 with internal bank 1 addresses unit 5.
Four clicks from there select F03/P09. The next single click selects F03/P01.

Start with 32 KiB. Validate 64 KiB first, then target 96 KiB. **128 KiB
is conditional** on measured memory usage, bus timing and safe handoff.
Reject configurations beyond the running firmware's validated limit. The
16-note directory remains shared across each logical pack. Estimated usable
pages are 123, 248, 373 and 498 respectively. Game support varies.

## Proposed implementation boundaries

These are engineering proposals for review during the relevant phase.

- Use a single checked mapping for firmware, USB and tests. Persist the
  selected logical pack's physical start index (0–44) tied to a layout
  generation. Resolve its logical number through the current layout. Never
  select an interior unit independently. Invalid selection with a valid
  layout falls back to F01/P01. Invalid layout disables normal writes.
- With one test Pico and no migration requirement, use contiguous folders
  in flash. For zero-based folder `f` and unit `u`, index = `9*f + u`.
  Offset = `0x098000 + index*0x8000`. Verify inputs before arithmetic.
  Map a game bank only when it is within the selected pack's span.
- Encode the first eight units as one start-bit mask per folder. Bit zero
  must be set. The next start or the end of unit 8 closes each span.
  P09 is implicit. Examples: `0xFF` for eight singles and `0x49` for 3+3+2.
  Keep versioned, checksummed, redundant layout records separate from
  frequently updated selection. Define interrupted-update recovery before
  enabling layout writes. Never guess ownership from erased-looking data.

| Standard console 2 MiB flash offsets, end exclusive | Size | Purpose |
|---|---:|---|
| 0x000000–0x040000 | 256 KiB | Firmware ceiling |
| 0x040000–0x052000 | 72 KiB | Reserved isolated test copies |
| 0x052000–0x05B000 | 36 KiB | Console recovery record and image |
| 0x05B000–0x08B000 | 192 KiB | Reserved space including recorder |
| 0x08B000–0x095000 | 40 KiB | USB scratch and two log sectors |
| 0x095000–0x097000 | 8 KiB | Two independent layout sectors |
| 0x097000–0x098000 | 4 KiB | Settled selection |
| 0x098000–0x200000 | 1,440 KiB | 45 physical units |

The RC build checks both the ELF and padded UF2 against XIP address
`0x10040000`. See [console recovery](phase-5c4.md) and [USB recovery](phase-4-4B.md).

**No automatic migration.** Old selection
metadata falls inside the new storage region. Do not interpret old bytes
as a valid new layout. Use a deliberate provisioning step for the test
device after approval and verified backups. Never autoformat on startup.

## Save integrity and USB

Keep the active image in SRAM. Keep each snapshot associated with the
original logical pack, layout generation and physical destination. Wait for
five quiet seconds, verify programming and recheck racing writes before
acknowledging a switch. Defer every navigation request, including P09, while
unsafe. Continue sampling gestures. Preserve ordered requests and explicit
overflow handling. Save selection separately after two settled seconds.
Do not claim atomicity across power loss.

The RP2040 has 264 KiB of SRAM. Two 128 KiB images leave only 8 KiB for
everything else. Even two 96 KiB images plus a 32 KiB snapshot leave only
40 KiB. Measure stacks, code, USB and staging together. Do not assume a
single-unit snapshot alone makes a multi-unit transaction safe.

Use USB only with the controller disconnected. Backup exposes one read-only
file per logical pack, including all five P09s, with the exact image size.
Capture the layout with full backups. In 4.6, use **Device → Manage device**
for verified captures and reviewed project pushes. In [Pack Manager 4.7](phase-4-7.md),
**Replace MPK** beside Format stages a 32 KiB image offline. Save the local
revision and review all differences before pushing. Physical writes require
separate confirmation. Verify all 45 images after reconnecting.
Pack Manager must reject ambiguous devices, incompatible firmware, stale
layouts and size mismatches. No writable general-purpose USB disk.

## Pack Manager direction

1. Show each folder's logical packs, capacity, physical ownership and fixed
   P09. Keep P09 available for backup and restore. Block resizing it.
2. Preview joins and splits. Save and verify affected images and the layout
   before explicit confirmation. Two standard filesystems cannot be joined
   by concatenation. Never expose the halves of an expanded save as standard
   packs. Define the protected configuration protocol before device writes.
3. Parse valid MPKs offline and show notes, page usage and integrity issues.
   Add export and import with filesystem reconstruction and round-trip tests.
4. Recommend consolidation offline using pages, the 16-note limit, game
   compatibility, duplicate identifiers, locked packs, requested headroom
   and folder boundaries. Explain rejected moves. A recommendation never
   changes a live pack. Random transfer-test images are not valid save fixtures.
