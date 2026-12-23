# Pack Manager projects and whole-card synchronization

**December 23, 2026.** [Phase 4.3 implementation and test results](phase-4-3.md)
cover the local editing and project milestones below. Phase 4.4 remains
a proposal. The USB protocol and firmware are unchanged.

## Working decisions

Project history restores project files only. The physical card is the
authoritative source of deployed saves. The proposed maintenance gesture
is three long BOOTSEL holds. Take a verified local snapshot before writing
and resolve differences entirely on the PC. Preserve the physical pack selection. Editor navigation, revision restore,
cloning and synchronization must never select a different pack on the device.

## What the user tested

The user confirmed move, copy, drag-and-drop and opening a combined Batocera
pack. Open MPK starts in the current directory and selects the chosen file
in its containing directory. Open local folder starts over in a separate
picker. Preserve the first behavior and remove the extra navigation.

## Proposed interaction

Keep the device project on the left and arbitrary local files on the right.
The primary operations stay distinct.

| Operation | Scope and result |
|---|---|
| Open local… | Start in the last local folder. Accept a file or the current folder. A file selects its row. Opening a directory lists supported files without requiring a selection. |
| New project | Create a directory with a new project ID, name, 45 formatted empty standard MPKs, layout, hashes and initial revision. No Pico required. |
| Save changes | Review and save all pending local edits, including edits in folders no longer visible. Preserve the previous state. No USB writes. |
| History | Browse saved revisions, compare changes and preview a complete project restore. |
| Clone | Copy one saved revision into a new independent project. Give it a fresh project ID and no device binding or sync baseline. |
| Device → Backup | Read the complete physical card into a new verified project directory chosen by the user. Opening or backing up a device never overwrites an existing working project. |
| Device → Pull | Capture the card locally and reconcile it with the open project. Preserve offline edits. |
| Device → Push (Flash State) | Review a saved revision and explicitly apply it to a compatible, identified Pico. Show the actual changed packs. This does not install a firmware UF2. |
| Device → Verify | Read the full device state and compare it with a named saved revision. Report every discrepancy without changing either side. |

## 4.3A — One picker and one editing session

The Phase 4.2 `Desk.CheckOpen` blocks navigation with unsaved files, and
`AllFiles()` enumerates visible rows. Move ownership to a session with one
active project, a cache of local documents and one chronological undo stack.
Treat a Batocera file as one document with four selectable members.
Resolve stable local paths, handle Windows case variations, reject links
and duplicate aliases, and check for external changes before writing.

Use an Explorer-style dialog with the normal file action and an explicit
**Use this folder** action. Windows offers [custom buttons](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-ifiledialogcustomize-addpushbutton)
and [current folder lookup](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-ifiledialog-getfolder).
Prototype this using the existing Windows build. Preserve typed paths,
keyboard navigation and cancel. Remember the local folder independently of
the project. Retain fixed-drive and path validation.

- Navigation changes the view only. Reopening an edited file shows its
  pending bytes. Show the pending count even when those files are hidden.
- One Undo reverses one action on both sides, including hidden documents.
  Discard confirms once and reverts **all** unsaved changes in memory.
  Explicit exports remain separate files. New managed files should be
  staged until Save.
- Review groups edits by full path, member and operation. Offer a way to
  reveal a hidden file. Keep moves together. No selective commits initially.
- Switching the left project or closing prompts Save, Discard or Cancel.
  A failed save leaves edits available. Do not silently reload a stale file.

**Exit test.** Move a note from directory A to the project, navigate to B,
change a bundle, return to A, undo across the boundary, then test discard,
save, stale files, two volumes and failure midway through replacement.
No navigation writes, no lost hidden edits and no duplicate file instances.

## 4.3B — Projects, revisions and restore

Keep ordinary MPKs and the existing layout and manifest readable. Store
versioned project metadata and revision history separately from the working
MPKs. Adopt a verified prior backup by creating a project copy. Keep the
original snapshot intact. Offer recovery for invalid backups. Never format
a device or an existing image implicitly.

**Recommended first version.** Take complete immutable project snapshots.
45 × 32,768 bytes = 1,474,560 bytes (1.40625 MiB) per revision before
metadata. Even 100 such revisions use about 141 MiB. Start with simple
copies and verified hashes. Add deduplication only if needed. Normal history
should survive copying the whole project to a new PC.

Record revision ID, parent, timestamp, optional message, layout, ordered
pack identifiers, lengths, hashes and local pack settings. Distinguish the
current saved revision, unsaved changes and last verified device revision.
Check revision contents before restore. No automatic history deletion.

**History view.** Show when, what changed, optional message, device
verification result and changed packs. Drill down into added, removed and
changed notes, capacity and layout. Fall back to raw hashes for images that
cannot be parsed. Preview and restore any revision as one pending change.
Saving creates a new revision so a restore is itself reversible. Keep device
pairing, connection information and verification records outside restored
content. Do not roll the device's last verified baseline backwards.

**Project-only restoration.** Never read, require or modify external MPKs,
emulator containers or removable directories when restoring a revision.
Save-time recovery copies and rollback for an incomplete local save remain
separate from version history. A completed move out of a project will not
be reversed on the external side by restoring a project revision. Resolve
pending edits before starting a restore. Restoration never writes to a Pico.

Extend existing `.cpak-history` recovery with a durable transaction record,
prepared images and verified before-images. On interrupted startup identify
incomplete writes and offer recovery before further edits. File replacement
is atomic per file at best. Test interrupted operations across volumes.
Publish a successful revision only after all affected files verify.

**Exit test.** Start offline, save twice, restore the first revision, save
again and recover the second. Exercise stale, missing and damaged snapshots,
unplugged external storage, cloning, interrupted writes and imported
Phase 4.2 backups. Never let a plan for expanded packs overwrite the
validated active layout. Editable design previews may travel with a project
while expanded image creation and deployment remain gated by Phase 6.

## 4.4A — Device identity and read-only comparison

The current USB serial string in `code/usb_descriptors.c` is shared.
The FAT serial in `PakFiles.cs` identifies mode and target. Neither uniquely
identifies a Pico. Preserve their legacy interpretation for legacy operations.
The pinned SDK's `pico_get_unique_board_id` reads the external flash ID on
RP2040. Prototype exposing that value through a versioned capability query.
Test stability over resets, firmware updates and USB modes. Reject missing,
invalid or ambiguous IDs for writes. It is an identifier, not authentication.
A replacement flash chip can change identity.

Give projects independent IDs. Let the user pair an unbound project with
a physical ID after reviewing the alias, device contents and differences.
Use an editable local alias for humans. A clone starts unpaired. Record
the identity and exact revision verified on successful backup or deployment.
Warn when another local project refers to the same physical device.

Define full content as layout and every raw pack including P09. Verify
identity, firmware capabilities and generation separately. Retain the device's selected pack. Do not treat changing selection
as save drift. Firmware, USB identifiers and local history are outside
the deployed state. A blank Pico still needs separate bootloader firmware
and provisioning before project synchronization.

**Exit test.** Test two devices or simulated identities, wrong device,
reconnect, stale layout, unchanged state, one modified pack and all 45
changed. Run the comparison and full verification read-only first.

## 4.4B — One user operation for full or delta deployment

`code/device45.c` deliberately permits only one fully received image for
the selected, persisted target. The automatic reset ends that session.
Keep the current one-pack path. Add a separate, reviewed, explicitly armed
maintenance mode for batch operations. Prototype a versioned USB command
interface with a simulated backend before picking the final transport.
Avoid exposing a writable general-purpose disk. Use USB only with the
controller disconnected. Keep unsupported firmware read-only in this flow.

### Pull, edit and push

Keep one long hold for backup and two for selected-pack restore. Add three
long holds for maintenance. Defer classification until the full grouping
window expires after release. Test exact boundaries, mixed input and four
or more holds. Two holds must never fire during a three-hold sequence.
This gesture is a design decision, not yet implemented. Physical entry
allows negotiation only. Require explicit approval of the final push.

1. **Capture.** Before any device write session, read the physical card
   into a new local recovery directory. Verify completeness, checksums
   against the device and durable local readback. Record device identity,
   layout, generation, selection, firmware version, time and all 45 raw
   images, including P09, erased and damaged data. For a literal full-flash
   backup include a separate 2 MiB raw dump on the original Pico. The
   current USB volume exposes only pack contents. A raw dump requires a
   new read command and must never be automatically flashed back. If the
   required backup fails, stop before any write, including journal updates.
2. **Reconcile locally.** Treat the snapshot as immutable. Compare the last verified common revision, captured card and
   saved project locally for each pack. Use a separate working copy. No live reads for conflict
   decisions. Preserve independent local edits and keep newer device saves
   by default. Explicitly review intentional reversions, first pairing and
   any missing common baseline. Never assume an all-FF card is new.
3. **Edit and save.** The user can pull, edit and save a new local revision
   during maintenance. Disconnection does not invalidate local work.
   The snapshot remains available, but authorization to write expires.
4. **Preflight and confirm.** Before pushing, recheck identity, session,
   layout and all device hashes against the snapshot, including skipped
   images. If unchanged, reuse that verified backup for this batch. Any
   drift or reconnect requires a fresh capture and reconciliation. Show
   the target, backup path and precise delta. Never silently replace local
   work. With identical contents perform no writes.
5. **Deploy.** Bind the approved revision, device, layout, target list and
   before/after hashes to a single batch. Exclude concurrent device edits.
   Reject malformed transfers, stale inputs and unapproved targets. Stage
   and verify one standard image at a time. Verify each programmed image.
6. **Verify.** Independently read back the entire layout and all 45 packs.
   Advance the common baseline only on complete agreement. Preserve the
   recovery snapshot on failure, cancellation or interruption. Keep at
   least the last successful pre-write snapshot until superseded by another
   verified recovery point. A second push requires a new pre-write backup.

The proposed automatic capture gate covers Pack Manager writes. Review
the legacy individual restore path before applying the same guarantee
there: it currently exposes only the selected pack. A full preflight must
precede that mode or the new manager must route writes through maintenance.
Ordinary N64 gameplay saves do not depend on a connected PC.

| Relative to last verified state | Default |
|---|---|
| Only project changed | Propose writing the changed image |
| Only device changed | Carry it into the proposed local revision. Review before saving |
| Both now identical | Skip |
| Both changed differently | Stop for review. Offer device copy, project copy or manual note reconciliation |
| Layout or identity differs | Stop and revalidate ownership. No blind delta writes |

Example: the player saves Doom on the console after the last backup, then
adds Fighting Force to a different pack on the PC. Import the newer Doom
pack into the project first. The next delta can write just Fighting Force.
If both edits affect the same pack, preserve both images before resolving.

### Interrupted writes and acceptance

The 2 MiB layout starts pack storage at 0x98000. A second complete 1,440 KiB
collection cannot fit alongside the first. One button can coordinate many
writes, but a power cut can leave a mixture of revisions. Evaluate a
reserved scratch unit and redundant progress journal with explicit linker
and storage guards. Never borrow P09. Keep verified host recovery copies.
After interruption, block normal operation on ambiguous data, re-identify
the Pico and re-read all packs before offering resume or restoration.
Do not promise whole-card atomicity.

Test interrupted erase, program, verify, reconnect, host crash, duplicate
commands, wrong Pico, unexpected device-side saves and wrong generation.
Require byte-for-byte full verification after recovery. Check Windows
disk warnings and legacy one-pack isolation. A physical device write or
firmware deployment needs explicit approval. Keep this track separate
from the PCB-dependent Phase 5 bus milestone.

## Open policy questions

- Recommend mandatory capture and reconciliation before every push, with
  no separate manual Pull click when the session already has a verified,
  current snapshot. Test stale snapshots, insufficient disk space, unplug
  during review, interrupted push, no-op push and intentional rollback.
- Confirm whether backup requires a raw 2 MiB dump in addition to logical
  state. Keep firmware installation and raw recovery outside normal Push.
