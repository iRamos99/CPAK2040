# CPAK2040 Pack Manager 1.0 RC1

Windows desktop application for managing Nintendo 64 Controller Pak saves. The executable includes the provisioning utility and standard console firmware. RC1 is a test build. The combined installer and general-purpose runtime still need a fresh-board hardware test.

**Never connect USB while the board is in a controller.** Wait for the steady save LED to go out before removing power. Keep a separate copy of important saves.

## Set up a new board

Use one original non-W Raspberry Pi Pico (RP2040, 2 MiB) and a known-good USB data cable. Use the CPAK2040 PCB for console play. Clone startup has been inconsistent. Pico W and Pico 2 are unsupported.

1. Start **CPAK2040-Pack-Manager-1.0-rc1.exe** with the Pico disconnected. Choose **Device → Set up a new Pico**. Use this wizard only on a new, empty board. For an existing device, follow the backup procedure below. Never use provisioning to repair an error.
2. Hold BOOTSEL while connecting USB. Release when **RPI-RP2** appears. Approve **Initialize Pico**. Wait for repeating half-second LED pulses. If the light stays solid or the pulses never start, stop. A disappearing drive alone does not establish success.
3. Unplug after the success pattern. Confirm the step, then reconnect the same board holding BOOTSEL. Approve **Install firmware**. Expect one slow blink, a pause and one fast blink for F01P01.
4. After startup, hold BOOTSEL until the brief cue at about two seconds, then release. Wait for **CPAK46USB**. The wizard checks the installed image and three full reads. For an interrupted setup, **Resume new Pico setup** skips installation only for a new, unpaired, blank board already running this runtime.
5. Choose **Backup as project**, a local parent folder, project name and device alias. Keep the original recovery copy. Choose **Format and save locally** to prepare all 45 blank Paks. Skipping leaves the physical Paks blank.
6. **Review push** and inspect the board ID and all 45 proposed changes. Confirm the physical write only when correct. Keep USB connected through completion and automatic return. Reopen **Manage device** and require 45 equal and zero different.
7. **Establish the first saved selection.** Safely eject, unplug and reconnect normally. After startup, tap once to select F01P02. Wait at least five seconds and for the LED to go dark. Reconnect normally and confirm one slow and two fast blinks. A new board can show F01P01 by default before a selection has been written. The console requires a verified selection. To return to P01, tap four times for P09, wait for feedback, then tap once and let the selection settle.
8. Recheck all 45 Paks in **Manage device**. Eject and unplug before trying the controller. Use disposable saves for RC testing. If the game requests repair, decline and inspect a backup first.

## Back up an existing device

Connect normally outside the controller. Enter CPAK46USB as in step 4. Choose **Device → Manage device**. Opening the window captures and compares automatically. Refresh after a change. Inspect the alias, board ID, active Pak and differences. **4.6 unified** identifies the USB protocol. Explorer can copy the read-only MPKs. Cancel Windows format or repair prompts.

**Backup as project** creates and opens a new local copy of the device. Pairing and the pencil icon for renaming affect local metadata. For a different Pico, choose **Clone for this Pico**. It captures the destination board as a new project and stages the source images for review. Discard returns to the destination's original contents. **Clone saved project** makes an independent offline copy without establishing a device baseline.

## Edit and organize saves

- **Open project** loads the left matrix. Its dropdown also offers new and cloned projects. New projects start formatted. Select a Pak to inspect its notes, pages and free space. A standard Pak holds up to 16 notes and 123 data pages.
- **Open local** browses folders and MPKs on the right. A combined Batocera image contains four controller slots. Choose a slot and copy the desired notes into a writable Pak. Keep the original container as a backup.
- Select a note and choose **Copy** or **Move** toward the other pane, or drag between inspectors. Review both source and destination before saving a move. Export a note or an entire MPK for a separate copy. Import a note to add it. **Replace MPK** stages replacement of the whole selected image.
- Format a blank Pak before adding notes. **Format all unformatted packs** handles eligible blanks. Preserve any image marked **Check** for inspection. Formatting an existing image removes its notes.
- **Lock** protects a Pak during editing. **Consolidate** previews moves using available pages, note slots and reserved capacity. Review exclusions before staging. **Layout** merges and splits eligible adjacent units within a folder. Work on a clone. 64 and 96 KiB layouts are offline only. P09 stays separate. Expanded projects cannot be pushed.
- **Undo** reverses the last staged operation. **Discard** drops all pending edits, including files in other local folders. **Save** reviews affected paths and creates recovery copies. Add a revision message for project edits. **History** restores project files only. External files require their own recovery copies.

## Sync without losing newer saves

1. Save or discard local edits before syncing. Open **Manage device** and review the fresh comparison. Treat the physical Pico as the source for changes made during play. **Pull** stages selected whole Paks for review. Save the staged edits locally. Inspect conflicts before overwriting either version.
2. **Preview push** simulates the transfer. **Push to device** opens the physical write review. Check the revision, changed Paks, retained selection and recovery location. Cancel on any unexpected change. Only the final confirmation starts a write.
3. After reconnect, verify all 45 images. If interrupted, preserve the capture under `%LOCALAPPDATA%\CPAK2040\Captures`, reconnect the same device and inspect recovery status. Do not reprovision, format or copy FLASH.BIN to the bootloader.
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

## Credits

Based on [zwenergy's CPAK2040](https://github.com/zwenergy/CPAK2040). Includes firmware built with Raspberry Pi Pico SDK and TinyUSB. Keep the project license, dependency notices and corresponding source with any distribution.
