# CPAK2040 Pack Manager 1.0.0 RC2

Use Pack Manager on Windows to back up a CPAK2040 Expanded board, edit notes and layouts, and apply a saved revision. The EXE bundles the provisioning utility and the RC2 firmware for standard and expanded Paks. RC2 setup and upgrade still need hardware acceptance. Use disposable saves during testing.

**Never connect USB while the board is in a controller.** Wait for the steady save LED to go out before removing power. Keep a separate copy of important saves.

## Set up a new board

Use a genuine original non-W Raspberry Pi Pico (RP2040, 2 MiB), the CPAK2040 PCB, and a known-good USB data cable. Clone boards can look identical in BOOTSEL. Tests found intermittent USB startup on one clone setup and live navigation that waited for a game menu transition on another. Use an original Raspberry Pi board for RC2. Pico W and Pico 2 are unsupported.

1. Start **CPAK2040-Pack-Manager-1.0.0-rc2.exe** with the Pico disconnected. Choose **Device → Set up a new Pico**. Use this wizard only on a new, empty board. For an existing device, follow the backup procedure below.
2. Hold BOOTSEL while connecting USB. Release when **RPI-RP2** appears. Approve **Initialize Pico**. Wait for repeating half-second LED pulses. If the light stays solid or the pulses never start, stop. A disappearing drive alone does not establish success.
3. Unplug after the success pattern. Confirm the step, then reconnect the same board holding BOOTSEL. Approve **Install firmware**. Expect one slow blink, a pause and one fast blink for F01P01.
4. After startup, hold BOOTSEL until the brief cue at about two seconds, then release. Wait for **CPAK46USB**. The wizard checks the installed image and three full reads. For an interrupted setup, **Resume new Pico setup** skips installation only for a new, unpaired, blank board already running this runtime.
5. Choose **Backup as project**, a local parent folder, project name and device alias. Keep the original recovery copy. Choose **Format and save locally** to prepare all 45 blank Paks. Skipping leaves the physical Paks blank.
6. **Review push** and inspect the board ID and all 45 proposed changes. Confirm the physical write only when correct. Keep USB connected through completion and automatic return. Reopen **Manage device** and require 45 equal and zero different.
7. **Establish the first saved selection.** Safely eject, unplug and reconnect normally. After startup, tap once to select F01P02. Wait at least five seconds and for the LED to go dark. Reconnect normally and confirm one slow and two fast blinks. A new board can show F01P01 by default before a selection has been written. The console requires a verified selection. To return to P01, tap four times for P09, wait for feedback, then tap once and let the selection settle.
8. Recheck all 45 Paks in **Manage device**. Eject and unplug before trying the controller. Use disposable saves for RC testing. If the game requests repair, decline and inspect a backup first.

## Back up an existing device

Connect normally outside the controller. Enter CPAK46USB as in step 4. Choose **Device → Manage device**. The window captures and compares automatically. Refresh after a change. Inspect the alias, board ID, active Pak, layout generation, and differences. Explorer can copy the read-only logical MPKs. Cancel Windows format or repair prompts.

**Backup as project** creates and opens a new local copy of the device. Pairing and the pencil icon for renaming affect local metadata. Between two standard layouts, **Clone for this Pico** captures the destination board as a new project and stages the source images for review. **Clone saved project** makes an independent offline copy without establishing a device baseline.

## Upgrade an existing CPAK2040 board

1. For a board with the 45-unit RC1 or Phase 6 layout, mount CPAK46USB and use **Manage device → Backup as project**. Keep the verified full flash capture and the individual MPKs. Finish any pending push or save recovery before upgrading. A board with an older layout needs a separate backup and migration plan.
2. Check the SHA-256 of the supplied **CPAK2040-Expanded-1.0.0-rc2.uf2** against **SHA256SUMS**. Eject the drive, disconnect USB, then hold BOOTSEL while plugging it back in. Copy the runtime UF2 to **RPI-RP2** and wait for the board to restart. The new-board wizard is only for empty boards.
3. Mount CPAK46USB again. In **Manage device**, check the board ID, active Pak and layout generation against the backup. Verify the paired project before any further writes. A firmware-only downgrade from an expanded layout to RC1 is unsupported. Preserve a matching full backup for rollback.

## Edit and organize saves

- **Open project** loads the left matrix. Its dropdown also offers new and cloned projects. New projects start formatted. Select a Pak to inspect its notes, pages and free space. A standard Pak holds up to 16 notes and 123 data pages.
- **Open local** browses folders and MPKs on the right. A combined Batocera image contains four controller slots. Choose a slot and copy the desired notes into a writable Pak. Keep the original container as a backup.
- Select a note and choose **Copy** or **Move** toward the other pane, or drag between inspectors. Review both source and destination before saving a move. Export a note or an entire MPK for a separate copy. Import a note to add it. **Replace MPK** stages replacement of the whole selected image.
- Format a blank Pak before adding notes. **Format all unformatted packs** handles eligible blanks. Preserve any image marked **Check** for inspection. Formatting an existing image removes its notes.
- **Lock** protects a Pak during editing. **Consolidate** previews moves using available pages, note slots and reserved capacity. Review exclusions before staging.
- **Layout** merges or splits adjacent units within a folder. Merge once for 64 KiB and again for 96 KiB. Each Pak uses one note directory. Formatted capacities are 123, 248, and 373 pages. P09 stays a separate 32 KiB Pak. Save the new layout before reviewing a push to an RC2 board.
- **Undo** reverses the last staged operation. **Discard** drops pending edits. **Save** reviews affected paths and creates recovery copies. Add a revision message for project edits. **History** stages an earlier project revision. Save it and review a push to restore that revision to the board.

## Sync without losing newer saves

1. Save or discard local edits before syncing. Open **Manage device** and review the fresh comparison. Treat the physical Pico as the source for changes made during play. **Pull** stages whole Paks when the layouts match. For a different device layout, use **Backup as project**. Save the staged edits locally and inspect conflicts before replacing either version.
2. **Preview push** simulates the transfer. **Push to device** opens the physical write review. Check the revision, changed Paks, selection, layout changes and recovery location. A layout push requires a verified common revision. Only the final confirmation starts a write.
3. After reconnect, verify every logical image and the layout. If a push was interrupted, preserve the capture under `%LOCALAPPDATA%\CPAK2040\Captures`, reconnect the same device, and use **Review recovery** with the original paired revision. If recovery cannot verify the batch, preserve the full backup and stop before another write.
4. Choose **Device → Safely eject Pico**. If Windows refuses, close open Pico files and Explorer windows, then retry. Never force removal during a write.

## BOOTSEL and LED reference

| Action | Result |
| --- | --- |
| One tap | Next Pak, P09 wraps to P01 |
| Two or three taps | Next or previous folder, starting at P01 |
| Four taps | P09 in this folder |
| Five or more taps | Ignored |
| Hold after startup on USB | Release at the two-second blink for CPAK46USB |
| Hold while connecting USB | RPI-RP2 bootloader |

Keep taps under 350 ms and grouped less than 350 ms apart. Pause between commands. Slow pulses count folders and fast pulses count Paks. A steady light during a save means wait. The firmware waits for five quiet seconds before committing and verifying a save. Wait for selection feedback and allow at least two seconds for selection persistence. Some games need a restart to reread the Pak. See **Device → Navigation & LED guide** for a demonstration.

## Game compatibility

Turok 2 and Tony Hawk's Pro Skater 2 saved across banks in a 96 KiB test. Quake II displayed a negative free-page count on an expanded Pak. Four taps selected P09, where Quake II saved settings successfully. Use P09 for games that expect a standard 32 KiB Pak. If a game prompts to format or repair a Pak with saves, decline and check a backup first.

## Credits

Based on [zwenergy's CPAK2040](https://github.com/zwenergy/CPAK2040). Includes firmware built with Raspberry Pi Pico SDK and TinyUSB. Keep the project license, dependency notices and corresponding source with any distribution.
