# Phase 4 — Offline Controller Pak tools

**Host checks PASS** on base revision `bfaebf5`. The Python command line
works on local copies of standard 32 KiB MPKs. The Windows Pack Manager
continues to handle USB transfers. No firmware update is needed.

## Phase 4.1 Windows Pack Manager (historical)

The current build opens the [Phase 4.2 workspace](phase-4-2.md).
The instructions below describe the phase-4-concept branch.

Run `./tools/windows/build.ps1 -V02 -SideBySide` from PowerShell to build
`artifacts/CPAK2040-Pack-Manager-v02-45-phase4.1.exe` alongside an open
Phase 3 manager. The usual `-V02` build includes the same features at its
usual filename. Close that executable before replacing it. Neither version
of the Windows offline feature requires Python or a connected Pico.

1. Choose **Offline saves** in the main window. **Open MPK** accepts one
   local image, including arbitrary filenames. **Open backup folder** looks
   for the numbered MPKs described below. Select an invalid row for its
   exclusion reason. The window works with snapshots. Reopen files after
   changing them externally.
2. Select a pack, then a note, and choose **Export note**. To import, select
   the destination pack and choose **Import into copy**. Pick a .cpnote and
   give the new MPK a fresh name. Open the result to check it. The original
   files and USB selection stay unchanged.
3. For a preview, open a numbered backup folder, select a source row and
   check any packs to exclude. P09 stays locked. Set page and slot reserves.
   Optional rules use the syntax below without --allow. Separate multiple
   rules with semicolons. Selecting another pack clears the rule field.
   **Preview selected pack** lists proposals without executing them.

### Phase 4.1 verification

- **PASS** Native Windows tests cover note serialization, relocation,
  malformed images, duplicates, both capacity limits, placement constraints,
  exclusive file creation and hidden form selection and lock events.
  Both 40- and 45-pack Windows file regression suites and eight Python
  offline test groups passed.
- **PASS** A local copy of a supplied 32 KiB image had a valid empty
  directory, all 123 pages free and all payload bytes FF. The Windows and
  Python importers produced identical MPKs for the synthetic ABC0.A note.
  Re-export matched the note exactly. The original image hash was unchanged.
  No user image is included in source control.
- **NOT RUN** Interactive file dialogs, populated commercial game saves,
  emulator gameplay and N64 hardware. Save contents are opaque to the tool.

To reproduce the cross-check, run the synthetic demo and export below.
Use a fresh output path and a working copy of a formatted empty pack.

```powershell
./.build/OfflineTests.exe .build/empty.mpk .build/ABC0.cpnote .build/windows.mpk
python tools/pak_offline.py import .build/empty.mpk .build/ABC0.cpnote .build/python.mpk
Get-FileHash .build/windows.mpk, .build/python.mpk
```

## Try it with synthetic saves

Use Python 3.9 or later from the repository root. No packages are required.
Generate a new folder once, or use the existing demo folder on the test PC.

```powershell
python tests/offline.py --demo .build/phase4-demo
python tools/pak_offline.py inspect .build/phase4-demo
python tools/pak_offline.py plan .build/phase4-demo F01P01 --reserve-pages 10 --reserve-notes 1
```

Slot 03 on F01P01 contains ABC0.A. Its three pages are fragmented. The
preview prefers F01P03 because it already has a note and has sufficient
free space. P09 remains available for compatibility. These files exercise
the filesystem only. Their data is synthetic and has no game semantics.

To copy that note into a separate image, use new output names each time.

```powershell
python tools/pak_offline.py export .build/phase4-demo/F01P01.MPK 3 .build/ABC0.cpnote
python tools/pak_offline.py import .build/phase4-demo/F01P03.MPK .build/ABC0.cpnote .build/combined.MPK
python tools/pak_offline.py inspect .build/combined.MPK
```

## Using backup files

- Work on copies on a fixed local disk. Keep the original backup and
  SHA256SUMS.txt together. Never point this tool at a connected device.
  Windows rejects removable drives. On other systems use local paths.
- Inspect accepts one image or a directory of F01P01.MPK through F05P09.MPK
  files. Missing files are unavailable. Invalid files print an exclusion
  reason. Inspect exits nonzero on any exclusion. The tool checks filesystem
  consistency, not the backup manifest or game-specific payload checksums.
- Use the printed 1-based slot for export. Names show supported Latin
  characters, with other codes shown in brackets. Identity comparisons use
  the full raw game, company, extension and name fields.
- Export writes a project-specific .cpnote containing CPAKNOTE, version
  byte 1, the original 32-byte entry, whole payload pages in chain order
  and SHA-256 of all preceding bytes. The checksum detects accidental damage.
- Import creates a new MPK, never overwriting an existing path. It preserves
  the original note header except for the starting page if occupied. It
  reconstructs links, mirrors both allocation tables and checks the result.
  Payload bytes and identity survive relocation. A re-export can differ in
  the start pointer and resulting checksum. No delete or automatic repair.
- The planner previews emptying one source into other valid standard packs
  within its folder. It places larger notes first and chooses the tightest
  available page fit, breaking ties by pack number. It accounts for earlier
  proposed placements. This heuristic can miss a feasible arrangement.
  UNPLACED entries explain the constraint and yield a nonzero exit code.
  Keep the source even when only part of a plan fits.

Example with a locked pack and explicit game compatibility rule:

```powershell
python tools/pak_offline.py plan .build/phase4-demo F01P01 --lock F01P03 --allow 4E5A5A453031=F01P02 --reserve-pages 10 --reserve-notes 1
```

Repeat --lock per pack and --allow per game. Use the 12 hexadecimal digits
from inspect (game plus company), then a comma-separated list of allowed
destinations. Unlisted games may use any eligible standard pack. No game
database or expanded-pack compatibility is assumed. Reserves default to
zero for both pages and directory slots. Locks and P09 protection apply to
planning only. The preview never executes moves or changes device layout.

## Validation

The parser checks four ID copies and both ID checksums, the single-bank
flag and count, both allocation tables and their checksum, occupied entries,
duplicate identities, and complete disjoint chains. It conservatively
excludes inconsistent copies, orphan pages and nonzero unused entries.
Random USB transfer patterns and erased flash are expected to fail.

Format references include the [Mupen64Plus formatter](https://github.com/mupen64plus/mupen64plus-core/blob/master/src/device/controllers/paks/mempak.c),
[libdragon formatter and note encoding](https://github.com/DragonMinded/libdragon/blob/trunk/src/joybus/mempak.c)
and [libreultra file state](https://github.com/n64decomp/libreultra/blob/master/src/io/pfsfilestate.c).

```powershell
python tests/offline.py -v
cmake --build .build/phase3-v02
python tests/run.py .build/phase3-v02/CPAK2040-v02-45-standalone-dev.elf
./.build/PakFilesTests-v02-45.exe
```

| Result | Evidence |
|---|---|
| PASS | Eight offline test groups. Independent formatted vectors with a libdragon ID, fragmented chains, corruption, relocation, byte-exact round trip when the original start is available, independent 123-page and 16-note limits, protected placements and 45-file preview with no changes |
| PASS | Existing host regressions, simulated Windows file operations, ELF and UF2 guards. Phase 3.1 firmware unchanged at 35,320 bytes and estimated 148,280 bytes static SRAM including stack reservations |
| NOT RUN | Commercial game saves, emulator gameplay, N64 hardware and expanded images. No real game save fixture was supplied |
