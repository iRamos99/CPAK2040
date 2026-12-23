# Phase 4.3 — Local projects and editing sessions

**Host checks PASS.** Based on `2fe7090`. This Windows build keeps the
[dual-pane tools](phase-4-2.md) and adds project history and cross-folder
editing. No new firmware is needed. The physical card keeps its active
selection. [Device synchronization](projects.md#44a--device-identity-and-read-only-comparison)
is a separate Phase 4.4 proposal.

## Getting started

Run these commands from the repository root in PowerShell.

```powershell
./tools/windows/build.ps1 -V02 -SideBySide
./artifacts/CPAK2040-Pack-Manager-v02-45-phase4.3.exe
```

- **New project** asks for a parent folder and name. The resulting
  directory has a new project ID, 45 independent formatted 32 KiB images,
  the generation-1 layout, checksums and an initial saved revision.
- **Open project** accepts a project or a Phase 4.2 backup. A verified
  backup can still be edited directly under its old recovery rules.
  Choose **Clone** to adopt it into a new project with history while
  preserving the source. Unverified collections remain read-only.
- **Clone** copies the current saved contents and pack locks to a new ID
  and independent initial revision. No history, pairing or device sync
  records are inherited. History also offers **Clone selected**.
- **Open local** starts at the current or last-used local directory. Choose
  a file or navigate to a folder and click **Use this folder**. The picker
  accepts MPKs on local fixed drives. Managed folders on the right are
  read-only. Keep emulators and other editors closed during saves.

## Editing across folders

Edits stay in memory while browsing. Return to a directory to see the
pending version. The pending file count includes hidden directories.
Each four-controller container is one document. **New MPK** stages a new
local file. Explicit exports still create independent files immediately.

Ctrl+Z reverses one operation, including both sides of a move. **Discard**
reverts the whole unsaved session after confirmation. When closing or
switching projects, choose Save, Discard or Cancel. **Save changes** or
Ctrl+S opens a review of all affected paths, controller numbers and note
changes. Double-click a row to return to that file. Enter an optional
revision message and choose **Save all**. Save is all-or-nothing during
normal operation. Keep all affected storage connected throughout the save.
Stale or linked targets are rejected. Failures leave the pending edits
available. Export a pending image before discarding if it needs to be
reconciled with an outside change.

Project locks are versioned. Save an edited pack before locking it.
Locks on ordinary external files stay local to the session. P09 cannot
participate in a merge or consolidation. Expanded layouts remain previews.

## History and recovery

The project directory contains ordinary MPKs, LAYOUT.txt, SHA256SUMS.txt
and PROJECT.txt. Copy the whole directory, including .cpak. Each managed
save publishes a new .cpak/HEAD pointing to a complete snapshot under
.cpak/revisions. The revision records the project and parent IDs, UTC
timestamp, message, pack locks and hashes of the layout and ordered file
manifest. The pointer includes the record hash. Only revisions reachable
from HEAD are part of history. An aborted save can leave an unpublished
directory. Do not manually edit snapshots or pointers.

1. Open **History** and choose a revision. The default comparison is
   against its parent. Note changes are listed when readable, with raw
   image hashes as a fallback.
2. Check **Preview restore against current project** to see what would
   change. Unlock affected current packs first if their contents differ.
3. **Stage project restore** loads the earlier project contents and locks
   as one undoable edit. This reads no external save files. Verify the
   result and save to append a new revision. The existing history remains
   accessible. The Pico and external directories are never rewound.

Each full snapshot costs about 1.41 MiB plus metadata. Save-time safety
copies in .cpak-history consume additional space. External-only changes
do not create project revisions. Per-file recovery copies and transaction
logs are separate from user-requested revision restoration.

File replacement is atomic per file at best. Before applying replacements,
the app verifies safety copies and writes a transaction record beneath
`%LOCALAPPDATA%/CPAK2040/Transactions`. This folder also stores the last
picker directory and completed records containing local paths and hashes.
After an interrupted batch the next launch offers to verify a completed
save or roll back **that interrupted batch**. The latter may include
external files listed in the transaction. Reconnect the affected disks
first. Unknown bytes block recovery. Newly created files are moved aside
when rolling back. If a file is missing or changed unexpectedly, preserve
all versions and recovery folders before investigating. Keep independent
backups. No guarantee is made against sudden power loss.

## Acceptance record

```powershell
./tools/windows/build.ps1 -V02 -SideBySide
./tools/windows/build.ps1
./.build/OfflineTests.exe --emulators .build/phase41
cmake --build .build/phase3-v02
python tests/run.py .build/phase3-v02/CPAK2040-v02-45-standalone-dev.elf
```

The emulator command uses local user-supplied files from the previous
phase. They are excluded from source control.

| Outcome | Checks |
|---|---|
| PASS | Native picker creation, filter, starting folder, custom button and event registration without opening the modal dialog |
| PASS | Hidden WinForms navigation across directories, case-insensitive reopen, undo, discard, staged creation and stale-file refusal |
| PASS | New project, independent clone, lock persistence, head rollback, damaged snapshot rejection and repeated restore with both external directories removed |
| PASS | Simulated interrupted save verification and rollback, plus a batch spanning C: and E: with an injected failure |
| PASS | Windows 40- and 45-pack regressions, seven emulator bundles, two populated notes, unchanged originals, full Python and firmware checks |
| NOT RUN | Interactive picker, keyboard and dialog walkthrough, process kill during replacement, actual power loss, emulator gameplay or hardware tests |

For a manual check, create a project, change packs in two local folders
and return to the first. Inspect the pending count, undo once and check
the hidden edit. Save, reopen and preview the initial revision. Move the
external test folders away before restoring. Verify that only the project
changes and that the previous revision can still be cloned.

## Operator results, December 23

PASS on My Collection for restoring the initial revision, copying notes to
F01P09 and F01P01, saving and reviewing the change list. Creating MemPack02
and moving notes into F01P01 also passed. The operator confirmed the revised
local picker was easy to navigate. Visual cleanup can follow functional testing.
