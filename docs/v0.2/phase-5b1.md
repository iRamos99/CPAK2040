# Phase 5B.1 · Two-Pico wiring test

Use only the two spare boards on the isolated fixture. No N64, controller,
assembled CPAK or external supply. The same image runs on both spares.
Use one USB cable at a time. Disconnect before moving it between boards.

## Fixture

- Connect physical pin 38 to 38 (ground) and 39 to 39 (VSYS).
  Keep VBUS and 3V3 separate. On first power in each direction verify both
  3V3 rails, shared VSYS and near-zero VBUS at the unconnected port.
- Match GP0–14 and GP26–28 through individual 1 kΩ resistors.
  Match GP15–22 through individual 680 Ω resistors. Use three 10 kΩ
  pull-ups from GP26, GP27 and GP28 to the original Pico's own 3V3.
- The initial clone-powered measurements were 5 V VBUS, 4.7 V VSYS,
  3.3 V on both boards and 0.02 V on the original Pico's VBUS.

## Build and run

Use the project's SDK 1.5.1 and Arm GNU 13.2.Rel1 Windows environment.

~~~powershell
cmake -S code -B .build/phase5b1 -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_LINK_TEST=ON
cmake --build .build/phase5b1
python tests/run.py .build/phase5b1/CPAK2040-v02-phase5b1-link.elf --batch
~~~

With explicit approval, install `CPAK2040-v02-phase5b1-link.uf2` on each
spare via its own RPI-RP2 bootloader. Hold both BOOTSEL buttons during
the first cold connection if firmware is unknown. Once one has this image,
only hold the other board's BOOTSEL during its installation. Release
before copying. Verify a distinct ID on each board before SCAN.
Use the actual Windows port each time.

~~~powershell
./tools/link-test.ps1 -Port COM6
./tools/link-test.ps1 -Port COM6 -Action SCAN
~~~

The host checks the CDC device identity first. ID alone runs no scan.
The optional BOOTSEL action reboots just the connected board into the
ROM loader. Do not run it during a scan. A manual BOOTSEL start remains
available. USB baud-rate and vendor automatic resets are disabled.

## What a pass means

All bus pins idle as inputs with weak internal pull-ups. No signal is
actively driven high. SCAN requires the USB serial port with DTR asserted.
The PC-connected board pulls GP0 low for 6 ms and releases. The peer
expects GP0 followed by GP2–22, GP26–28 in order. For each request it
checks for a single expected low for 4–10 ms and all pins released,
then pulls GP1 low for 5 ms. The sender checks the request, samples
the reply 2.5 ms after release and checks idle before advancing.
GP1 is checked by every returned acknowledgment. A fresh GP0 resyncs.
An incomplete sequence expires after 50 ms of idle time.

A failure names the requested pin, stage and mask of GPIOs observed low.
A missing GP1 reply can also mean the remote board saw a different pin
or did not run. Disconnect before inspecting wiring. Repeat in the opposite
direction for reciprocal coverage. This slow test cannot measure resistor
values, independently identify every fault, verify high-speed release
or establish readiness for console operation.

## Validation

Original and current HEAD c4fa7a2 plus local diagnostics. PASS host suite,
including synthetic opens, swaps, multiple lows, malformed pulse length,
timeout and timer wrap. PASS ELF and UF2 boundaries. Text 32,336 bytes,
data 0, BSS 3,648, static total 35,984 bytes before stack and heap.
BSS ends at 0x200089A0. UF2 [0x10000000,0x10007F00) below 0x10060000.
No flash erase or program symbols linked. This is a separate diagnostic
target using the SDK default system clock. The 5B SRAM target stays separate.
PASS clone identity 50552078B0BD381C on COM6.
PASS original identity E66540F0A363662C on COM7 after the operator
confirmed reverse-power readings. Both spares received the same link UF2.

FAIL initial original-to-clone run. All 11 scans stopped at GP8 (physical
pin 11) with `reply-GP1 low-mask=00000000`. GP0 and GP2–7 had received
acknowledgments. The sender observed GP8 low locally, then all high at
reply time. This does not establish which end failed. Later lines were
not reached.

FAIL reverse run. All five clone-to-original scans stopped at the same
GP8 reply stage.

PASS after pin repairs on 2026-12-31. The clone on COM6 initiated five
consecutive scans and all returned `PASS 26 lines`, including GP8.
The original on COM7 then initiated five consecutive scans with the same
result. All 10 post-repair scans passed. The exact wiring fault was not
isolated. High-speed SRAM transactions and bus release remain untested.

