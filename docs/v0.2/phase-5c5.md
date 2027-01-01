# Phase 5C.5 live navigation on the assembled original

Development build for E66540F0A3599F2B only. Keep USB disconnected while
installed in a controller. Standard layout only. The journal, recovery
limitations and standalone USB behavior follow [5C.4](phase-5c4.md).

On controller power, tap once for the next Pak, twice for the next folder,
three times for the previous folder or four times for P09. Folder changes
start at P01. P09 wraps to P01. Keep taps under 350 ms and allow more than
350 ms after the last release. Long, mixed and excessive gestures do nothing.
The latest completed destination replaces older blink feedback. A steady
LED takes priority during the five quiet seconds and verified save.
Avoid input during flash programming since core 0 cannot sample then.

Core 0 verifies the staged Pak in spare SRAM. Core 1 checks the old write
sequence and waits for 32,768 consecutive idle samples of /OE and /WE
before changing pointers. An intervening write forces a retry after save.
Release and acquire ordering protects buffer ownership. A write to the new
image before acknowledgment remains dirty. The spare doubles as the frozen
snapshot only outside a handoff. After two settled seconds core 0 verifies
the new selection before committing that Pak. Keep power on until feedback
finishes and at least five seconds after selection. Continuous writes can
delay navigation indefinitely. Eight commands fit including any in flight.
Overflow cancels waiting commands, preserves an outstanding handoff, blocks
new navigation and signals rapid blinking after saves. Stop testing on rapid
blinks, which can also indicate a storage fault.

## Build and checks

```
cmake -S code -B .build/phase5c5 -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_LIVE45=ON
cmake --build .build/phase5c5
python tests/run.py .build/phase5c5/CPAK2040-v02-phase5c5-live45.elf --batch
```

- PASS build on working tree based on c4fa7a2. Text 44,532 bytes,
  data 0, BSS 146,720. Copy-to-RAM static total 191,252 of 270,336 bytes
  before stacks and other overhead. UF2 ends at 0x1000AE00 exclusive
  below 0x10040000. The compiled serve loop has no calls. It, BOOTSEL
  sampling and flash routines are in SRAM. Both cores mask interrupts
  during console service. GPIO output changes remain data-mask limited.
- PASS host suite, handoff races, save during programming, overflow,
  archive simulation and Quake II prompt replay (528 schedules per valid
  window). Replay checks the bus model. Physical latency remains unmeasured.
- Artifact `artifacts/CPAK2040-v02-phase5c5-live45.uf2` SHA256
  `0E00B9496F00AC707D3023BEA0BCE1F325A307C6E13E239787F97134A3AC77C3`.

- PASS approved transfer and USB readback on E66540F0A3599F2B, F01P01.
  Flash CRC32 3AA6B3F8 matched DEVICE.BIN. All 174 payload pages and
  45 MPK views matched. From offset 0x40000 onward every byte matched
  the 5C.4 post-console archive. Baseline `.build/5c5-before-console.bin`.

## Original test plan (requires the original baseline)

1. With one controller, start Quake II on F01P01. Confirm the existing
   setup loads. Leave the Pak manager and wait for a quiet menu.
2. Tap once, expect two fast blinks. Wait five seconds after feedback
   with LED off. Cold boot holding Start and check F01P02 is empty.
   Stop on any repair prompt. Avoid saving through cached game state.
3. Save a distinct setup to F01P02. Wait through steady LED and five
   more seconds. Cold boot and check the settings load.
4. In a quiet menu try four taps for P09, then one for P01. Cold boot
   and check the original setup. Check two taps for F02P01 and three
   for F01P01. Wait for each indication and settled selection.
5. Power off after saves finish, remove from controller and connect USB
   alone. Compare all 45 Paks against the pre-console capture before Push.

## Subsequent tester session

- FAIL tester reported no live switching on controller power. Selection
  worked on external power. Startup counts worked but taps gave no LED
  response. Do not assume a game refreshes a cached Pak.
- PASS host control test for four taps while P09 is already selected.
  Expect nine fast pulses without any bus samples. On hardware try this
  first after a fresh boot on P09, before any other gesture. Then try
  one tap to P01. Only the latter requires a buffer handoff. The archived
  Retry and Repair traces begin with both strobes low for about 6 us.
  They do not establish the sustained idle state in a game menu.
- 5C.5A hardware PASS for P09 reselect on fresh boot (nine blinks).
  FAIL for NEXT after reselect and NEXT on fresh boot. After NEXT,
  P09 reselect also gave no feedback. Host reproduction with simulated
  low strobes leaves NEXT awaiting acknowledgment and COMPAT queued.
  Actual menu strobe levels remain unmeasured. Avoid stacking gestures
  because a later idle interval could release queued commands.
- PASS two identical USB flash reads, CRC32 95DE19D9, same firmware,
  selected F03P01, clean console journal and 45 matching MPK views.
  Local capture `.build/5c5-recheck-95de19d9.bin`. F02P09 has Quake II
  on pages 5–7. F03P01 also has Tony Hawk's Pro Skater 2 on pages 8–34.
  F01P01 now has no notes and matches USB scratch. F01P03 contains
  Quake II. The tester confirmed both F01 changes were intentional.
  The other 41 images are unchanged.
- PASS simulated 100 ms press on the new capture followed by continuous
  idle and reboot into F03P02. This does not establish actual idle levels.
- NOT RUN physical interrupted-write recovery or rollback.
