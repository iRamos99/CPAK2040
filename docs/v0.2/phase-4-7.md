# Phase 4.7 — Pack Manager device workflows

**Ready for interactive Windows testing.** Based on `300d168` on
`pack-manager`. Use the [4.6 standalone firmware](phase-4-6.md) unchanged.
The [approved mockup](mockups/manage-device.html) uses sample data.
The desktop build is `artifacts/CPAK2040-Pack-Manager-v02-45-phase4.7.1-dev.exe`.

## Working with a Pico

Connect one standalone Pico with the N64 controller disconnected. After
startup hold BOOTSEL until the two-second cue, release and wait for CPAK46USB.
The toolbar shows Connected, Offline or a warning for multiple devices.

1. Choose **Device → Manage device**. Resolve any unsaved edits first.
   Opening and refreshing capture the current Pico to a new local recovery
   folder. Keep captures private. Use **Open capture folder** to inspect one.
2. Confirm the board ID, active selection, project and saved revision.
   Hover over a segment to identify the pack. Blue marks differences.
   The table compares whole images. Hover over a row for note changes.
3. When all 45 images match a paired project with no pending recovery,
   the manager records the saved revision as verified. A mismatch preserves
   the previous common revision. The refresh arrow repeats the check.
4. **Pull** stages selected whole images from the verified local capture.
   Only unlocked device-only changes are preselected. Review before saving.
5. For a single file, select a project pack and choose **Replace MPK**
   beside Format. Choose a different 32 KiB MPK. Stage multiple replacements
   offline, undo or discard them, or save one revision. Check unreadable
   images carefully. An erased or damaged replacement can remove saves.
6. **Preview push** simulates a deployment without writing or advancing
   verification. **Push** and the toolbar's **Push to device** take a fresh
   capture and prepare the physical review. Check the board ID, revision,
   recovery folder, active selection and every replacement. Cancel leaves
   the saved project intact. Only **Write to this Pico** or an explicit
   recovery confirmation authorizes a write.
7. Keep USB connected through verification. If readback times out after
   firmware completion, reconnect and refresh. Do not repeat the push.
   Close Manage device and use **Device → Safely eject Pico** when idle.

## Pairing and cloning

- Each project can belong to one board. Several projects can refer to the
  same board. The pencil changes only this project's local alias. Pairing
  alone cannot authorize differences without a verified common revision.
- With another board connected, open its paired project, make a backup as
  a new project, or choose **Clone for this Pico**. The clone starts with
  the destination board's verified contents and a new project identity.
  The source project's saved pack images are then staged as one undoable
  edit. Source history, locks and pairing stay with the source project.
  Discard returns to the destination's original contents. Save and review
  the differences before any push.
- **Clone saved project** in the main toolbar remains an independent
  offline copy. It does not establish a baseline for a new device.

## December 24, 2026 — Development results

| Scope | Result | Evidence |
| --- | --- | --- |
| 4.7A and B — theme and comparison | PASS on host | Dark and light offscreen renders, 45 segments, three changed rows, match and mismatch verification |
| 4.7C — device identity | PASS on host | Alias preserves baseline, unpaired and different boards cannot auto-verify |
| 4.7D — local editing | PASS on host | Cancel, lock refusal, replacement and undo, existing save and transfer tests |
| 4.7E — physical review | PASS on host | Confirmation renders in both themes, simulated HID, locks and stale-session checks |
| 4.7F — independent destination | PASS on host | Staging, undo, save, retained baseline and unchanged source revision |
| Interactive Windows | PASS for automatic verification and toolbar push preparation | Tester confirmed both entry points. Physical writes were not reported in this pass. |

## Save review

**Save** lists all pending project and local files together. Hover over a row
for its full path. Double-click the row or select it and press Enter to return
to that file without saving. An optional revision message appears when a
project is involved. **Save all** commits local changes only. **Cancel** or
Escape keeps edits pending.

## 4.7.1 — Consolidation and layout previews

Both windows use the Studio theme and keep their proposals in memory.
Closing either window leaves project files, unsaved edits and the Pico unchanged.

- **Consolidate** suggests destinations for notes in the selected standard
  pack. Adjust the free pages and note slots to retain per destination,
  then press Preview or Enter. The game/company column supplies the hex
  identifiers for optional destination rules. Unplaced notes include reasons.
  P09 and other folders remain reserved.
- **Layout** displays the selected folder. Select a proposed pack to see
  its physical units and estimated capacity. Merge right joins adjacent
  groups. Split last unit removes one unit from the selected group and
  displays it separately. P09 stays fixed. A disabled merge explains the
  constraint, including locks and duplicate notes.
- Standard firmware still exposes 45 separate 32 KiB packs. Offline
  planning can continue before the PCB arrives. [Phase 5](roadmap.md)
  requires an assembled board to verify standard saves and bus timing.
  Phase 6 starts with a single 64 KiB pack. Physical layout editing also
  requires a reviewed update protocol, recovery and confirmation flow.
  96 KiB and 128 KiB estimates do not establish game support.

Host checks cover both themes, placement and reserve limits, merge, split,
the P09 boundary and unchanged source images. Manual UI testing is pending.

## Regression commands

Run from the repository root with the [development tools](../development.md)
and the configured 4.6 build directory. Emulator checks require local fixtures.

~~~powershell
./tools/windows/build.ps1 -Studio
./.build/OfflineTests.exe --emulators .build/phase41
cmake --build .build/phase46
python tests/run.py .build/phase46/CPAK2040-v02-45-phase4.6-dev.elf --batch
~~~

All seven emulator bundles passed. The 4.6 UF2 ends at 0x1000A500
exclusive, below 0x1008B000. The [firmware measurements](phase-4-6.md)
remain applicable. No device operations are part of these tests.

## Interactive acceptance checklist

- Open a matching project and check automatic verification, refresh,
  capture folder, alias editing, resize and both themes.
- Replace a disposable pack, undo, then stage again and save. Check the
  strip and preview. Use the toolbar shortcut and cancel the physical
  review. Confirm that the original Pico data still matches its capture.
- Test a pull and undo it. Confirm pending recovery and conflicting or
  locked changes block ordinary deployment.
- With a second test board, verify the mismatch choices and clone workflow.
  Check the original project and both boards remain unchanged after staging.
- Test actual writes only with separate approval and verified backups.
  Verify automatic readback, cold-start retention and safe eject.
