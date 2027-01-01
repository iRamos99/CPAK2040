# Phase 5B.2 · Isolated 32 KiB SRAM tests

Only for the [two spare boards](phase-5b1.md). Use one cable. Keep both
boards away from the console. The original runs the [volatile SRAM image](phase-5b.md)
with VBUS absent. The clone is the USB-C powered stimulus and capture board.
Do not use the 5B.1 SCAN command against the SRAM image.

## Reproduce

Use SDK 1.5.1 and the Windows ARM 13.2.Rel1 environment.

~~~powershell
cmake -S code -B .build/phase5b2 -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_BUS_TEST=ON
cmake --build .build/phase5b2
python tests/run.py .build/phase5b2/CPAK2040-v02-phase5b2-master.elf --batch
~~~

After explicit approval use the 5B.1 ID and BOOTSEL commands to replace
the spare original E66540F0A363662C first, using its Micro-USB port.
Install only CPAK2040-v02-phase5b-bench.uf2 there. USB power disables
the emulator. Disconnect, then use only the clone's USB-C port to replace
50552078B0BD381C with CPAK2040-v02-phase5b2-master.uf2. No provisioning.
For rollback use ROM BOOTSEL to restore the link image on each board.

The master waits for serial commands. Use the detected COM port.
Run individually, stop at the first error, and keep the console disconnected.

~~~powershell
./tools/bus-test.ps1 COM6 ID
./tools/bus-test.ps1 COM6 SLOW
./tools/bus-test.ps1 COM6 MID
./tools/bus-test.ps1 COM6 FAST
./tools/bus-test.ps1 COM6 REPLAY
./tools/bus-test.ps1 COM6 OBS
~~~

Each sweep writes all addresses before reading any of them. Patterns are
00, FF, 55, AA, address low byte, and high byte XOR A5. The last two
together distinguish all 32,768 addresses. PIO at 125 MHz sets strobe
width to 10 µs, 4 µs and 984 ns respectively. The command also checks
the sampled write data. Address setup and hold have extra guard time.
REPLAY tests the two initial deselected writes and the selected Repair
write of 80 hex to address zero with a sentinel and extra readbacks.
It reproduces individual operations with conservative spacing.

OBS uses a second PIO state machine and DMA for 512 samples at nominal
16 ns intervals starting just after /OE assertion. It tests 00 and FF
against opposite weak pulls. Valid time measures when all data bits
settle relative to the first sample. Bias return includes the wiring,
pull resistance and capacitance. It cannot identify the exact instant
the output became high impedance. This fixture cannot establish the OEM
controller's sampling deadline or authorize console use.

## Validation log

Base and current commit c4fa7a2 with local diagnostics. PASS previous
5B and 5B.1 hashes unchanged, mixed target rejected, host tests and
ELF/UF2 range checks. Master text 35,124 bytes, data 0, BSS 5,708.
Static total 40,832 bytes before heap and stacks. ELF end 0x10008934,
UF2 [0x10000000,0x10008A00) below 0x10060000. No flash erase/program
symbols. PASS transfers, original steady LED reported and master serial ID.

FAIL first SLOW preflight on 2026-12-31. Diagnostic build reported
125 MHz, GPIO input 0x01000000 and idle low mask 0x1C000000. All three
control inputs appeared low before the first transaction. The 5B.1 link
test used weak pull-ups. Both 5B.2 programs disable internal control
pulls at idle to check the fixture's external bias.

The builder found 10 kΩ series links in place of the control pull-ups.
After rework the original Pico has three 10 kΩ pull-ups to 3V3. GP26
and GP28 use 1 kΩ series links. GP27 (/OE, physical pin 32) uses 2 kΩ.
With an ideal 0 V driver GP27 settles at 0.55 V low instead of 0.30 V.
The larger resistor also affects edge timing. The tester samples /OE on
its own side of this resistor, so include the fixture in timing results.

PASS post-repair fixture run, 2026-12-31. Operator confirmed three
idle levels near 3.3 V and steady original LED. COM6 reported ID
50552078B0BD381C and idle 0x1D000000. SLOW and MID passed once and
FAST twice. All six patterns passed across 32,768 addresses in each
sweep, totaling 786,432 writes and 786,432 verified reads. REPLAY passed.

PASS 11 OBS runs (22 windows). All measured /OE low intervals were
992 ns at 16 ns resolution for the programmed 984 ns pulse.

| Byte | Stable from first sample | Return to opposite bias |
| --- | --- | --- |
| 00 | 192–272 ns | 624–640 ns |
| FF | 192–256 ns | 816–848 ns |

BLOCKED console timing sign-off. Guarded cycles leave extra turnaround
time. These measurements do not establish the exact output disable time
or minimum safe read-to-write spacing.

