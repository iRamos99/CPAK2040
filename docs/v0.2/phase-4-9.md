# Phase 4.9 — New Pico setup and reference

[Manual setup](new-pico.md) remains available. Use the original 2 MiB Pico,
standalone and disconnected from the controller. This is development firmware.
Never provision a used or unknown board. Back up existing data first.

## Screen sketches

~~~text
Device / Set up a new Pico
  ✓ Prepare          Install runtime
  ✓ Initialize       Reconnect the same board with BOOTSEL held.
  • Install          RPI-RP2 (D)    4.6 unified USB
  · Connect          [ ] I confirmed the same board ...
  · Project
  · Initialize packs              Cancel   Install firmware

Device / Navigation & LED guide
  Short clicks     1 Next pack    2 Next folder    3 Previous    4 P09
  Startup          Folder [03]    Pack [05]       ●    Replay
  Status           Slow / fast    USB entry       Busy
~~~

## Workflow and bench checks

1. Start offline with a known new Pico. Use one USB data cable. Check that
   wrong board IDs, extra devices and missing media prevent transfer.
2. Confirm initialization. Wait for repeating half-second pulses before
   reconnecting the same board in BOOTSEL mode. A missing volume alone
   cannot prove success. Stop on solid LED or uncertain transfer. Never
   automatically repeat provisioning. If already initialized, resume at
   runtime installation only after observing the success pattern.
3. Confirm the 4.6 runtime transfer. Expect F01P01, then hold until the
   two-second blink and release. Cancel any Windows format or repair prompt.
4. Verify the capture and create a paired project. Check all 45 packs against
   the original device. Keep the capture private. Stop on unexpected contents.
5. Test skipping initialization. Separately test formatting erased packs,
   saving locally and reviewing the normal push. Confirm the target ID and
   retained F01P01. Verify after cold start as in the manual guide.
6. Test guide playback in both themes, including F05P09.

The bootloader cannot establish prior use or prove continuity across resets.
Keep the same board connected throughout except for the instructed reconnect.
Only the explicit transfer buttons write UF2 files. Pack initialization uses
the existing reviewed push with its own physical write confirmation.

## Development build

Use the [Windows toolchain](../development.md) with Pico SDK 1.5.1,
Arm GNU 13.2.Rel1, Ninja and CMake 3.29.6. Run from the repository root.

~~~powershell
cmake -S code -B .build/div4-PROVISION -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_PROVISION=ON
cmake --build .build/div4-PROVISION
cmake -S code -B .build/div4-UNIFIED -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_UNIFIED=ON
cmake --build .build/div4-UNIFIED
New-Item -ItemType Directory -Force artifacts | Out-Null
Copy-Item .build/div4-PROVISION/CPAK2040-v02-PROVISION-45.uf2 artifacts/CPAK2040-v02-PROVISION-45-div4.uf2
Copy-Item .build/div4-UNIFIED/CPAK2040-v02-45-phase4.6-dev.uf2 artifacts/CPAK2040-v02-45-phase4.6-div4-dev.uf2
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/windows/build.ps1 -Studio
python tests/run.py .build/div4-UNIFIED/CPAK2040-v02-45-phase4.6-dev.elf --batch
~~~

The build needs the two local UF2 files listed in [manual setup](new-pico.md)
under the ignored `artifacts` directory. They are embedded into
`artifacts/CPAK2040-Pack-Manager-v02-45-phase4.9.1-dev.exe`. No external
firmware files are needed when running that executable.

The Studio tests load both images and check the pinned SHA-256 values in
`SetupFirmware.cs`, RP2040 family, block order, size and contiguous addresses
below scratch at offset `0x8B000`. Provisioning contains 52 blocks ending at
offset `0x3400` exclusive and the runtime contains 165 ending at `0xA500`.
These ranges describe the UF2 transfers. The provisioning utility subsequently
initializes layout metadata. Rebuilt firmware may differ. Review artifacts
and target ranges before intentionally updating pins.

## Progress

| Stage | Status | Evidence |
| --- | --- | --- |
| 4.9A–B | PASS on host | Screen sketches, menu states, rendered guide and startup timing boundaries |
| 4.9C–E | PASS in simulation | Both embedded images, wrong image, invalid address, wrong board ID, multiple or changed targets, interrupted transfer without retry |
| 4.9F | PASS in simulation | Device change rejection, verified backup, pairing, format and save all 45, unchanged original capture and pairing baseline |
| 4.9G | Partial | Resumed onboarding passed on the Test A clone. Full divider-4 onboarding and cold restart passed on a fresh original Pico and a fresh clone. Four additional clones remain untested. |

On initial connection the wizard compares the captured runtime bytes with
the embedded payload, requires F01P01, and stops for unexpected pack data or
previous pairing on this PC. This check happens after installation. A
bootloader drive alone cannot provide the same information. The final wizard
screen reports local setup, with **Review push** handing off to Manage device.
Only the subsequent device verification confirms physical initialization.

## Test A — third-party RP2040, 2026-12-25

On the new clone, wizard step 5 stopped at the physical flash CRC. Ten
uncached 2 MiB reads at the stock build's 250 MHz system clock and divider 2
gave ten different CRCs. Cached reads hid the variation. All 45 pack views
were erased. Before changing firmware, two independent reads of the reserved
area agreed and the 45 files were backed up and verified separately.

From a7a890f with SDK 1.5.1 and the Windows development environment, run
the following in a separate build directory. Keep the normal wizard pins.

~~~powershell
cmake -S code -B .build/testA49 -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_UNIFIED=ON '-DCMAKE_ASM_FLAGS=-mcpu=cortex-m0plus -mthumb -DPICO_FLASH_SPI_CLKDIV=4'
cmake --build .build/testA49
python tests/run.py .build/testA49/CPAK2040-v02-45-phase4.6-dev.elf --batch
~~~

**PASS** host suite and runtime-only hardware test. Divider 4 gives nominal
62.5 MHz flash with the same 250 MHz system clock. Only the divider, boot
checksum and build date changed in the UF2. The diagnostic copy is
`artifacts/CPAK2040-v02-45-TestA-250MHz-div4.uf2`, SHA-256
`445C9FC0A5201818856513573960AE21BE3BBCB3D80B52F8B5A9A8519884F646`.
UF2 end 0x1000A500, reserved boundary 0x1008B000. Both ELFs report
42,164 bytes text, zero data and 146,572 BSS with copy-to-RAM.

All ten uncached reads matched the expected image byte for byte and reported
CRC 0xEDADDC39. The reserved area and all 45 packs matched the backup.
Two Pack Manager captures passed including HID identity and F01P01.
The original 4.9 wizard rejected Test A. Use 4.9.1 to resume without flashing.
The initial diagnostic run excluded cold restart, pack writes and console
testing. See the bench matrix below for follow-up results. The specific
electrical cause remains undetermined.

## 4.9.1 — Divider 4 default and stability check

All v0.2 builds now set the boot2 divider before SDK initialization. The
system clock remains at 250 MHz, above the rated 133 MHz. The post-link
check verifies the SDK 1.5.1 boot2 BAUDR instruction. Review this check if
changing SDK or boot code. Provisioning and unified USB use a fixed firmware
date stamp for reproducible hashes. Update the stamp and both pins deliberately
when cutting new firmware. Older 40-pack targets keep the SDK default.

**PASS** on a7a890f plus local changes. Both builds passed image checks.
The old divider-2 image failed the new gate as intended. Runtime bytes match
Test A exactly. Provisioning uses 13,224 bytes text and 3,464 BSS, with
UF2 ending at 0x10003400 before 0x10095000. Legacy build, host batch tests,
Studio tests and simulated unstable read rejection passed.

On the Test A clone, `.build/StudioTests.exe --verify-setup` checks the
connected board read-only. Step 5 passed three Windows unbuffered reads
against the CRC-verified capture, session check, exact runtime and blank
packs. Resume skips both UF2 steps. This check cannot certify long-term
reliability. Keep the normal pre-write capture and post-write verification.

### Bench matrix

| Board | Procedure | Status |
| --- | --- | --- |
| Test A clone (50552078C0C8879C) | Resume at Step 5, create project, format, push and verify | PASS (user reported). Cold restart not separately confirmed |
| Fresh original Pico | Complete wizard including both divider-4 UF2s, then power-cycle and verify | PASS (user reported, including power cycle) |
| Fresh clone 1 | Complete wizard, verify all packs, push note changes and check selection retention | PASS (user reported, including repeated power cycles) |
| Fresh clones 2–5 | Repeat one at a time and record individual results | NOT RUN |

### Test 3 — Fresh clone 1

The user reported **PASS** for each check after end-to-end installation.

- All 45 packs matched after several power cycles.
- Added notes to the first, second, middle and last packs. Verified the push
  immediately and again after a power cycle.
- Deleted notes, pushed the deletions and verified them immediately and
  again after a power cycle.
- Changed the active pack with BOOTSEL. The selection persisted through
  several power cycles.

Log board ID, LED patterns, stability outcome, project revision, retained
selection and 45-pack comparison per board. Stop on any unexpected result.
N64 timing and saves remain a separate hardware milestone.
