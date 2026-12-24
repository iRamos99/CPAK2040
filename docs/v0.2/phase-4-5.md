# Phase 4.5 Pack Manager workspace

This first 4.5 build follows mockup 02, with independent page and note
capacity from mockup 01. The new WPF workspace runs inside the existing
Windows application. It uses the same project and journal formats, edit
session, save review, device protocol and pairing metadata. No firmware
update or project migration is required.

## Build and launch

From the repository root on Windows with .NET Framework 4.x and WPF installed:

~~~powershell
& ./tools/windows/build.ps1 -Studio
& ./artifacts/CPAK2040-Pack-Manager-v02-45-phase4.5.3.exe
~~~

Close the existing manager first. Both builds share a single-instance guard.
The build leaves the existing 4.4B executable in place. The WPF styles and
layout are embedded in the new executable. The appearance preference is
stored in appearance.txt in the manager's local settings folder.

## Workspace

- The project arrow opens New, Clone and History. Open a project or verified
  backup on the left. The right path opens a local folder or MPK. The controller
  switch appears for supported four-controller files.
- Blue highlights the current editor selection. Selecting a cell leaves the
  physical Pico selection alone. Purple identifies the P09 compatibility
  column. The padlock is independent. An amber dot means an unsaved edit.
- A dash means unformatted (all FF). Empty formatted packs display 0/123.
  Check means the image cannot be read as a valid pack. Select it for details.
  Always preserve the original before manually formatting a Check image.
- Each inspector reports used pages and note slots. The game and company
  column displays original IDs. Double-click a note for properties.
- Select notes with Ctrl or Shift. Copy and Move follow the selected side.
  Drag between inspectors or from local notes onto a matrix cell. Hold Shift
  to move. The destination of a drop onto a cell becomes the editor selection.
- Copy, move and import offer to format an erased destination when required.
  Confirmation stages the format and transfer as one undoable edit. A failed
  transfer leaves both images intact. A Check image never gets this shortcut.
- Ctrl+Z undoes a step. Ctrl+S opens review for **all** pending files,
  including other directories. Saving is local. The footer counts project
  modifications separately from all pending files.
- The Device menu offers Maintenance and legacy USB tools. The status checks
  mounted volumes, so a powered Pico outside USB mode can appear offline.
  Push to device opens maintenance review. It never sends a batch directly.
  Use [4.4B deployment and verification](phase-4-4B.md) with compatible firmware.
  The presence of a maintenance disk alone cannot establish write capability
  or sync status.

## Validation and remaining work

The Studio build runs the Windows regression suite plus an offscreen WPF
test with disposable images. The test renders the initial workspace, dark
and light themes. It checks file selection, bidirectional copy, multi-select,
controller switching, format plus move, undo, P09 and verified local save.
The resulting PNGs in .build use synthetic data. They are layout previews.

Before using important saves, exercise the following using a cloned project
and disposable external files.

1. Resize the window, change themes and reopen. Check text and controls at
   100%, 125% and 150% Windows display scaling.
2. Drag notes both ways. Cancel an unformatted destination prompt, confirm
   it on a second try and undo. Check that locks and damaged images block
   accidental changes. Try a conflicting duplicate.
3. Save, inspect history, reopen and compare. Confirm that closing with
   pending changes offers Save, Discard and Cancel.
4. With the standalone Pico, check mode detection and capture. Confirm that
   Preview push lists only expected changes. Device writes require separate
   confirmation.

The workspace uses WPF. Secondary dialogs, including maintenance, history,
layout previews, and save review still use the existing WinForms controls.
The right pane supports local MPKs and combined emulator files. Second-project
editing, live physical selection indicators and a publisher database are
outside this first build. Interactive DPI, drag/drop and hardware validation
of the new workspace remain outstanding.


## 4.5.1 window sizing

The original Viewbox measured its own content and centered a 1010 by 610
workspace even in larger windows. A stretching grid now measures the client
area and scales down only when space falls below the workspace minimum.
The host regression test reproduced the original gap at 1404 by 860 and
checks startup, enlargement, shrinking and restoration through ElementHost.

## 4.5.2 bulk formatting

The operator reported a successful 4.5.1 functional run including project edits.
For [first setup with 4.4B firmware](new-pico-4-4B.md), create a paired project from the Pico first.
For offline use, **New project** already creates 45 formatted, empty packs.
Cloning and capturing preserve every original image.

Open the arrow beside **Open project** and choose **Format all unformatted
packs**. The command requires a verified working project. It lists eligible
packs before confirmation and stages one undoable edit. Only unlocked 32 KiB
images consisting entirely of FF bytes and without pending content changes
qualify. P09 follows the same rule. Existing empty filesystems, occupied
packs, unreadable images and right-pane files stay untouched. Save still
reviews all pending edits. Device deployment is separate.

Automated checks passed for 45 formatted packs on creation, cancel, 45-pack
initialization, one-step undo, save and reopen, unchanged capture files,
mixed eligibility and preservation of earlier edits.

## 4.5.3 Device menu

| Detected volume | Maintenance | Backup and restore |
| --- | --- | --- |
| Offline or multiple recognized devices | Disabled | Disabled |
| Backup or single restore | Disabled | Legacy tools for the mounted mode |
| Maintenance | Enabled | Project backup and restore through maintenance |

The project tools use Backup as project, Preview push, Push and Verify project.
They retain pairing, baseline, preflight and confirmation checks. A single
raw MPK restore still requires the writable restore volume. The manager
polls mounted volumes every three seconds and dismisses a stale menu when
the detected mode changes. Device detection does not switch firmware modes.

See the [unified USB plan and progress tracker](phase-4-6.md).
