# Phase 4.8 — Offline layout management

Development build on `pack-manager` based on `1907413`.
Use `artifacts/CPAK2040-Pack-Manager-v02-45-phase4.8.1-dev.exe`.

After a verified local save, the confirmation shows the file count and, for
project edits, the saved revision. Hover over a recovery row for its full path.
Use **Open folder** to inspect each copy. Saving locally leaves the Pico unchanged.
No Pico or firmware update is required. Keep the original project and
its device pairing intact by testing on **Clone saved project**.

## Try it on a local clone

1. Open a saved project, use the arrow beside **Open project** and choose
   **Clone saved project**. Give the copy a new name. Ordinary backup
   folders support previews. Staging requires a working project.
2. Select P01 in a folder with two unlocked, readable packs containing
   different notes. Choose **Layout → Merge right**. Check the proposed
   64 KiB image. A second merge produces 96 KiB if the notes fit.
3. Choose **Stage layout**. Review the before and after images, including
   renumbered packs. **Stage changes** returns to the matrix. U01–U08
   denote physical units. Each tile shows its logical number. P09 stays
   fixed. A locked pack that would be shifted blocks the operation.
4. Try **Undo** or **Discard**, then repeat and **Save** with a revision
   message. Reopen the project. Verify the notes and inspect the exported
   MPK as a single file in the local pane. Never restore a slice of that
   image as a standard Controller Pak.
5. **Split last unit** builds two new filesystems. Notes stay on the left
   where possible. The planner chooses a whole-note subset with the fewest
   pages needed on the right. A split can fail even if total capacity is
   sufficient. Move oversized notes to a suitable pack first.
6. **Consolidate** suggests destinations within the folder. Review reserves
   and optional game rules. **Stage moves** moves only placed notes and
   leaves unplaced notes on the source. P09 is excluded. Undo reverses the
   group. Save records the local revision.
7. Use **History** to stage and save the original revision. A split alone
   does not recreate previous pack IDs, note placement or unused bytes.
   History restores the saved images and their matching layout.

## Format and safety boundaries

- A rebuilt pack receives a fresh ID, one shared 16-entry directory and
  mirrored per-bank allocation tables. Chains use bank and page bytes.
  Bank zero reserves the ID, two tables per bank and two directory pages.
  Other banks reserve page zero. Usable pages are 123, 248 and 373 for
  32, 64 and 96 KiB. The reference for [directory offsets](https://github.com/n64decomp/libreultra/blob/master/src/io/pfsinitpak.c)
  and [allocation table checksums](https://github.com/n64decomp/libreultra/blob/master/src/io/contpfs.c)
  is the public libultra decompilation. Console compatibility is unverified.
- Rebuilding copies complete notes and verifies their data. Duplicate
  identities, directory overflow, invalid links and damaged source images
  prevent a merge. Erased inputs contribute no notes. A 128 KiB proposal
  is an estimate only. A 128 KiB local emulator bundle still represents
  four independent controllers.
- Expanded working copies use the header `CPAK2040 offline layout 2`
  in LAYOUT.txt. Five start masks describe the eight configurable units
  per folder. P09 is implicit. A folder with widths 3+3+2 has mask 49
  hexadecimal and logical images P01–P03 plus P09. P04–P08 are zero-byte
  placeholders for the fixed journal paths. They are not MPK images.
  Export individual logical packs through the app. Do not remove placeholders.
- The loader validates the masks against all image lengths and the saved
  revision. Changes to layout, images, manifest and HEAD use the existing
  save journal. An interrupted save may require local journal recovery.
  Project clones and revisions retain layouts. Standard layouts use the
  original 45-pack metadata.
- Expanded projects disable Manage device and Push. The deployment path
  independently rejects nonstandard shapes. Keep the original standard
  project for device work. Returning to 45 standard packs makes normal
  verification and pairing rules applicable again.

## Test procedure

Use the configured [Windows environment](../development.md) and the existing
Phase 4.6 build tree. Emulator fixtures are local test inputs.

~~~powershell
./tools/windows/build.ps1 -Studio
./.build/OfflineTests.exe --emulators .build/phase41
cmake --build .build/phase46
python tests/run.py .build/phase46/CPAK2040-v02-45-phase4.6-dev.elf --batch
~~~

## December 24, 2026 — Development results

| Step | Status | Coverage |
| --- | --- | --- |
| 4.8A — Project layouts | PASS on host | Mask validation, compact numbering, fixed P09, rejection of altered metadata and expanded push requests |
| 4.8B — Filesystems | PASS on host | 248 and 373 pages, links spanning banks, secondary-bank note starts, mirror and checksum validation, malformed links, CPNOTE transfer back to standard |
| 4.8C — Merge and split | PASS on host | Three standard images into one 96 KiB image, split back with byte comparisons, locks, duplicates, unsplittable note and same-session edits |
| 4.8D — Consolidation | PASS on host | Staging, stale preview rejection, reserve limits, insufficient space and undo |
| 4.8E — Persistence | PASS on host | Save, reopen, clone, injected replacement failure and rollback, restore expanded and standard revisions |
| Interactive Windows | PASS (user tested) | Cloned Layout Test 01, merged packs in F01, saved and reopened the layout, then split a combined pack |
| Expanded hardware | NOT RUN | Deployment disabled. Standard 4.6 firmware remains unchanged. |

The final Studio build, seven emulator fixtures and firmware host regression
suite passed. The first UI run measured a zero-width offscreen control.
The tests now render bitmaps separately from the native host sizing tests.
The latter still check four window sizes. The firmware image ends at
0x1000A500 exclusive, below the 0x1008B000 reservation. No device was
flashed, programmed or used to validate expanded pack behavior.
