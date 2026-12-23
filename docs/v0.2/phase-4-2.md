# Phase 4.2 — Dual-pane Pack Manager

Baseline `10bb092` on `phase-4-2`. Keep WinForms and the standalone
Windows build. Work on local files. USB operations stay in the existing
device dialog and require the existing explicit confirmation. No firmware,
Pico layout writes, automatic restores or console bus changes.

## Delivery plan

| Milestone | Behavior | Acceptance |
|---|---|---|
| A. Workspace | Open a validated CPAK2040 backup on the left and a local directory on the right. Show five rows of capacity tiles, separate P09, file list and two note lists. | Check layout, naming, sizes, SHA-256 and read-only recovery. Select each side independently without a Pico. |
| B. Filesystems | Distinguish erased, formatted empty, used, damaged and unsupported images. Create and format standard packs. Detect Batocera bundles by validating four separate filesystems. | Reopen new packs. Preserve all unrelated bytes in a bundle. Refuse ambiguous and expanded files. |
| C. Transfers | Copy and move multiple notes both ways with buttons and drag. Shift moves. Support export, import, delete, properties and duplicate skip, replace or cancel. | Simulate before applying. Enforce locks, identities, page and slot limits. Failed moves leave both ends intact. |
| D. Persistence | Stage edits, review changes, undo and save directly. Preserve the original backup and affected local files in recovery history. | Verify before and after, detect stale sources, refresh manifest, test rollback and recovery. No implicit save or unsafe overwrite. |
| E. Planning | Preview placements with reserves, game rules, locked packs and P09. Preview adjacent joins and splits within a folder. | Explain blocked moves and capacity. Keep actual resizing disabled pending Phase 6. |
| F. Validation | Exercise the release candidate with synthetic and local emulator files. | Verify Doom 64 and Fighting Force 64 round trips, combined notes, unchanged neighbors, Windows and host regressions. Report untested interactive and hardware behavior. |

Each step is committed locally. Use disposable test directories. Keep private
game files, temporary builds and machine-specific paths out of source control.
Gameplay validation depends on an emulator, compatible game and user session.

## Build and open (Phase 4.2)

For current builds use the [Phase 4.3 guide](phase-4-3.md).

Run from the repository root on Windows with the .NET Framework compiler.

```powershell
./tools/windows/build.ps1 -V02 -SideBySide
./artifacts/CPAK2040-Pack-Manager-v02-45-phase4.2.exe
```

The normal `-V02` build produces the same application without the phase
suffix. A build without switches still targets the original 40-pack manager.
No Python installation is needed for the Windows application. The existing
[Python CLI](phase-4.md) handles individual standard packs.

1. **Open backup** on the left. Choose the folder containing all 45
   F01P01.MPK through F05P09.MPK images, LAYOUT.txt and SHA256SUMS.txt.
   The supported layout is generation 1 with five FF masks. An unverified
   collection opens for recovery only. A matching manifest confirms file
   integrity even when a particular image has never been formatted.
2. **Open local folder** or **Open MPK** on the right. Both panes use local
   fixed disks. Keep backups and emulator files in separate directories.
   Close emulators before editing. Use a disposable copy for initial tests.
   A managed backup on the right is read-only.
3. Each tile reports used pages or the full note limit. Gray means erased,
   orange means check the diagnostic below, and purple marks P09. Blue
   highlights selection. Erased means all FF. Empty means a valid filesystem
   with no notes. Damaged means the standard parser rejected the structure.
   Random USB test patterns can also produce this message.
4. Choose a controller for a validated four-image bundle. A 128 KiB file
   must contain four independently valid 32 KiB images. Unsupported formats
   cannot be edited. Index order follows the file. No expanded filesystem
   is exposed as four independent packs.
5. Select notes with Ctrl or Shift. Drag across to copy, hold Shift while
   dragging to move, or use the directional buttons. Double-click a note
   for its identity, starting page and payload hash. The duplicate prompt
   offers replace, skip and cancel. A skipped move retains its source.
   A cancelled or failed batch stages nothing.
6. **Format** stages erasing the selected standard image or bundle member.
   **New MPK**, **Export MPK** and **Export note** create new files immediately
   outside managed collections. They never overwrite existing files. Reopen
   the folder to list newly created files. **Import** reads .cpnote files.
7. A star marks pending edits. Locks last while that folder is open and
   apply to the whole file on the right. Unlock before saving a changed file.
   Ctrl+Z undoes a staged action. **Discard** drops all pending edits.
   Ctrl+S or **Save changes** lists affected paths for confirmation. USB
   restore is separate under **Device / USB**. Saving never contacts the Pico.

### Planning

**Consolidate** previews a best-fit placement of the selected pack's notes.
It considers only formatted, unlocked destinations in the same folder and
reserves P09. Set the number of pages and slots to leave free. Use the game
and company code from the note list for optional allowed destinations,
for example `4E444D453544=F01P02,F01P03`. Separate rules with semicolons.
Unlisted games are assumed eligible for standard packs. Proposals do not
change files. A greedy search can leave notes unplaced even if another
arrangement might fit.

**Merge / split preview** starts with the selected folder. Select a block,
merge right up to four adjacent units, or split off the last unit of a
proposed group. The preview excludes P09, rejects duplicate identities
and reports the estimated page and 16-note limits. Closing discards the
proposal. Game support and 128 KiB operation remain unverified.

### Save safety and recovery

The app compares on-disk originals, writes and verifies independent copies
beneath `.cpak-history/<timestamp-id>` in each affected folder, then stages
replacement files in their destination directories. A managed edit preserves
the full 45-pack snapshot including metadata. A local edit preserves the
entire affected MPK, including all four members of an emulator bundle.
Save replaces individual files, refreshes the managed manifest and verifies
the result. Existing undo history clears after success.

Use a filesystem supporting Windows file replacement. Do not edit files
concurrently. Changes are atomic only per file. Software failures trigger
an attempted rollback. A crash, power interruption or competing writer can
leave a mixed collection. If interrupted, stop editing and preserve both
directories. Copy the matching history folders to fresh locations, verify
the complete managed backup with **Open backup**, and compare local copies
before using them. Retain original snapshots separately. History uses disk
space until manually archived or removed.

## Verification record

Run the optional emulator check only against a directory containing the
two named game files and compatible four-pack bundles. It copies inputs
into a new ignored .build directory. Output paths are printed for inspection.

```powershell
./tools/windows/build.ps1
./tools/windows/build.ps1 -V02 -SideBySide
./.build/OfflineTests.exe --emulators .build/phase41
cmake --build .build/phase3-v02
python tests/run.py .build/phase3-v02/CPAK2040-v02-45-standalone-dev.elf
```

| Outcome | Evidence |
|---|---|
| PASS | Both Windows builds and file tests, backup metadata failure checks, hidden WinForms selection, rendered workspace inspection, standard formatting, unsupported bundle rejection and layout boundaries |
| PASS | Multi-note skip/cancel/replace, undo, lock exclusion, page and note limits, stale-file rejection, injected failure and rollback across two directories |
| PASS | Seven emulator bundles (28 standard filesystems). Doom 64 and Fighting Force 64 combined into one pack, moved to controller 4 of a duplicate and read back with matching payloads. Controllers 1–3 and original files unchanged |
| PASS | Python independently verified the 45 demo hashes, filesystems and both note identities and payloads. Existing host regression suite and firmware overlap checks passed |
| PASS (user) | Pack-to-pack move and copy, drag-and-drop and opening a combined Batocera pack |
| PASS (user) | Open MPK starts in the current directory and selects the chosen file in its containing folder |
| UX issue | Open local folder starts from scratch. [Project workflow proposal](projects.md) covers a unified picker, session history and whole-card sync |
| NOT RUN | Emulator gameplay, real N64 bus, hardware restore with this GUI and power-cut recovery |

The side-by-side Windows build tested on December 23, 2026 had SHA-256
`6580A05FA8A623EF4D80776F6F80F018895C49B0EBA62D24CF0A5FA68152DCB0`.
The compiler can change the hash on subsequent builds.
