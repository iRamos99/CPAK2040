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
