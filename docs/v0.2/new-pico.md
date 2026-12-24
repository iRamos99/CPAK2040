# Set up a new Pico with 45 Controller Paks

This guide applies to 4.4B firmware with separate USB modes. [Unified USB](phase-4-6.md) is awaiting bench validation. Continue using three holds for maintenance on 4.4B.

Use this procedure for a **known fresh original Raspberry Pi Pico** with an
RP2040, 2 MiB flash and a USB data cable. This is the standalone development
firmware. Keep the board disconnected from the N64 controller throughout.
Use a trusted PC and connect just one Pico.

**Already running v0.2?** Skip provisioning. If the board has ever held
saves or its history is unknown, stop here. Back up and verify the existing
data before considering firmware changes. See [layout changes and rollback](phase-3.md)
and [4.4B recovery](phase-4-4B.md). Never use provisioning to clear a fault.

## Gather the files

Use these local files under `artifacts` or build them as described below.

| File | When to use it |
| --- | --- |
| `CPAK2040-v02-PROVISION-45.uf2` | Once, to initialize layout metadata |
| `CPAK2040-v02-45-phase4.4B-dev.uf2` | Runtime firmware with maintenance and HID push |
| `CPAK2040-Pack-Manager-v02-45-phase4.5.2.exe` | Windows project manager |

The provisioning utility leaves the pack contents alone. The runtime firmware
does not format packs on startup. Pack Manager creates their filesystems.

## 1. Provision and install

1. Hold BOOTSEL while plugging the Pico into USB. Release it once Windows
   mounts **RPI-RP2**. Check that INFO_UF2.TXT identifies RPI-RP2.
2. Copy only the provisioning UF2 onto RPI-RP2. The volume disappears as
   the utility boots. Wait for repeating half-second LED pulses. A persistent
   solid LED indicates failure. Stop if the success pattern never appears.
3. Once the pulses confirm completion, reconnect with BOOTSEL held. Confirm
   RPI-RP2 again. Copy only the 4.4B runtime UF2 and let the board restart.
4. Expect one slow blink, a pause and one quick blink for F01P01. Do not
   disconnect during programming. A board starting directly in recovery,
   or showing a persistent solid LED, needs investigation before proceeding.

## 2. Capture the device and establish its first project

1. After startup, hold BOOTSEL for about two seconds **three times**. Release
   for about half a second between holds. Wait two seconds after the last one.
2. Expect **CPAK44READ** with DEVICE.BIN and FLASH.BIN. Cancel any Windows
   format or repair prompt. Never copy a raw capture onto RPI-RP2.
3. Close other manager versions. Launch 4.5.2 and choose **Device → Maintenance**
   then **Capture / compare**. Confirm the board ID, F01P01, layout 1 and
   45 standard packs. The 4.4A capture label describes the file format.
   Keep the verified pre-write recovery folder private and intact.
4. Enter a recognizable device alias. Choose **Backup as project**, select a
   local parent directory, name the project and confirm pairing. The new
   project opens automatically. Its initial revision matches this exact Pico.

**Why start with Backup as project?** New project already creates 45 formatted,
empty packs offline. A new or cloned project with different contents has no
verified common revision with this device. Pairing alone cannot authorize
overwriting those differences. To bring in existing saves, import notes
into the project created from the device.

## 3. Initialize the packs locally

1. Inspect the matrix. On a fully erased pack region, all 45 cells show a
   dash. If you see unexpected data, **Check**, or any recovery warning,
   stop and inspect the capture before making changes.
2. Use the arrow beside **Open project → Format all unformatted packs**.
   Review the names and confirm. All 45 packs, including all five P09s,
   qualify on an entirely erased, unlocked project. One Undo cancels the
   whole staged operation.
3. Check for 0/123 pages and 0/16 notes. Choose **Save** and review the
   complete file list. Save the local revision, for example with the message
   “Initialize 45 packs”. The Pico still contains the original images.

## 4. Push once and verify after a restart

1. Keep the standalone Pico connected. Open **Device → Maintenance → Preview
   push**. If all 45 packs were erased and formatted, expect 45 replacements,
   1,440 KiB and selection F01P01 retained. Stop on conflicts, unknown baseline,
   unexpected targets or a different board ID.
2. After reviewing and authorizing the physical write, choose **Push**.
   Check the fresh recovery path, device, revision and target list before
   confirming **Write to this Pico**. The disk goes offline during the batch.
   Keep USB connected until Pack Manager reports firmware completion.
3. On success, reconnect normally. Confirm F01P01, repeat the three holds,
   and choose **Device → Maintenance → Verify project**. Expect **45 equal,
   0 different**. Preview push should now report no writes needed. Eject
   the maintenance drive when finished.
4. If the batch fails or power is lost, preserve the original recovery copy
   and saved revision. Follow [interrupted batch recovery](phase-4-4B.md).
   Do not re-provision or downgrade. Physical full-card initialization and
   interrupted-write recovery still need bench validation.

## Building from source

Use the [Windows development environment](../development.md#build-and-test).
Build the [provisioning target](phase-3.md) and [HID runtime](phase-4-4B.md)
in separate directories. The runtime output in `.build/phase44b` is called
`CPAK2040-v02-45-standalone-dev.uf2`. Confirm that its CMake cache has
`CPAK_BATCH:BOOL=ON` before using it. The standard non-HID build has the
same output name. The 4.4B filename above is the archived local copy.
Run `./tools/windows/build.ps1 -Studio` for the manager.

