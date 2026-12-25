# Set up a new Pico with 45 Controller Paks

**Pack Manager 4.9.1 dev** includes [guided setup](phase-4-9.md). Start
with the device disconnected. Choose **Device → Set up a new Pico**.
The executable includes both UF2 images. Use **Device → Navigation & LED
guide** to replay startup patterns even when offline. The manual procedure
below remains available.

If both installations already completed on a fresh unpaired board running
Test A or the 4.9.1 bundled runtime, connect in CPAK46USB and choose
**Device → Resume new Pico setup**. This starts at Step 5. Allow time for
three uncached 2 MiB reads. Stop on any mismatch. Never repeat provisioning
to resolve a verification error. For a paired or nonblank device, use Manage device.

Use [4.6 unified USB](phase-4-6.md) for this procedure. Boards still running
4.4B use [separate USB modes](new-pico-4-4B.md).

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
| `CPAK2040-v02-PROVISION-45-div4.uf2` | Once, to initialize layout metadata |
| `CPAK2040-v02-45-phase4.6-div4-dev.uf2` | Standalone runtime with unified USB |
| `CPAK2040-Pack-Manager-v02-45-phase4.9.1-dev.exe` | Windows project manager, development build |

The provisioning utility leaves the pack contents alone. The runtime firmware
does not format packs on startup. Pack Manager creates their filesystems.

## 1. Provision and install

1. Hold BOOTSEL while plugging the Pico into USB. Release it once Windows
   mounts **RPI-RP2**. Check that INFO_UF2.TXT identifies RPI-RP2.
2. Copy only the provisioning UF2 onto RPI-RP2. The volume disappears as
   the utility boots. Wait for repeating half-second LED pulses. A persistent
   solid LED indicates failure. Stop if the success pattern never appears.
3. Once the pulses confirm completion, reconnect with BOOTSEL held. Confirm
   RPI-RP2 again. Copy only the 4.6 runtime UF2 and let the board restart.
4. Expect one slow blink, a pause and one quick blink for F01P01. Do not
   disconnect during programming. A board starting directly in recovery,
   or showing a persistent solid LED, needs investigation before proceeding.

## 2. Capture the device and establish its first project

1. After startup, hold BOOTSEL **once** until the short blink at about two
   seconds. Release and wait at least 350 ms without pressing again.
2. Expect **CPAK46USB** with 45 read-only MPKs, DEVICE.BIN and FLASH.BIN.
   Explorer can copy files off the Pico. Use Pack Manager for writes. Cancel any Windows
   format or repair prompt. Never copy a raw capture onto RPI-RP2.
3. Close other manager versions. Launch 4.9.1 and choose **Device → Manage device**.
   Wait for automatic capture. Confirm the board ID, F01P01, layout 1 and
   45 standard packs. The capture format should read **4.6 unified**.
   Keep the verified pre-write recovery folder private and intact.
4. Choose **Backup as project**, select a local parent directory, name the
   project, enter a recognizable device alias and confirm pairing. The new
   project opens automatically. Its initial revision matches this exact Pico.

**Why start with Backup as project?** New project already creates 45 formatted,
empty packs offline. A new or ordinary offline clone with different contents has no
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

1. Keep the standalone Pico connected. Open **Device → Manage device → Preview
   push**. If all 45 packs were erased and formatted, expect 45 replacements,
   1,440 KiB and selection F01P01 retained. Stop on conflicts, unknown baseline,
   unexpected targets or a different board ID.
2. Choose **Push** in Manage device or use the toolbar's **Push to device**
   shortcut to start preparation directly.
   Check the fresh recovery path, device, revision and target list before
   confirming **Write to this Pico**. The disk goes offline during the batch.
   Keep USB connected through the automatic restart and verification of
   all 45 packs. If firmware checks passed but verification timed out,
   **do not repeat the push**. Reconnect as below and verify manually.
3. Once idle, close the management window. Choose **Device → Safely eject
   Pico** if mounted. If Windows refuses, close open files and try again.
   **Show details** displays the Windows diagnostic. Wait for safe removal
   confirmation before unplugging a mounted device.
4. Reconnect normally. Confirm F01P01, enter USB with one hold and choose
   **Device → Manage device**. Expect **45 match, 0 different** after
   automatic verification. Push should be disabled. Eject when done.
5. If the batch fails or power is lost, preserve the original recovery copy
   and saved revision. Follow [interrupted batch recovery](phase-4-4B.md).
   Do not re-provision or downgrade. Physical full-card initialization and
   interrupted-write recovery still need bench validation.

## Building from source

For the earlier 4.6.0 manager use **Capture / compare** on opening, set
the alias before **Backup as project**, then use **Verify project** after
reconnecting. Its toolbar opens Manage device without starting push preparation.

Use the [Windows development environment](../development.md#build-and-test).
Follow the [4.9.1 build steps](phase-4-9.md#development-build) to generate
both divider-4 images and embed them in the manager.

