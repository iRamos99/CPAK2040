# Phase 5C.5B handoff diagnostics

Assembled original E66540F0A3599F2B only. Inherits [5C.5](phase-5c5.md)
including active saves, selection persistence, queue rules and the 32,768
idle sample requirement. No forced switch. Diagnostics use RAM only.
A pending command can still complete later.

## One-tap test

1. With the board outside the controller, hold BOOTSEL for two seconds
   after startup on USB and release. Verify CPAK46USB, firmware and saved
   images before testing. Allow for the deliberate P09 selection in 5C.5A.
2. Safely eject, unplug USB and install with console off. Use one controller.
   Boot Quake II normally. Record the startup counts and wait in a quiet
   menu until the LED is off and saves have finished.
3. Record the LED, tap BOOTSEL once for about 100 ms, then record for
   35 seconds without additional taps or game actions. Do not save,
   repair or format. A normal destination count means the switch completed.
4. Keep power on for any steady busy indication and at least five seconds
   after selection feedback. Power off before removing. Never attach USB
   while installed. RAM measurements disappear on reset.

## Reading the report

After two seconds continuously awaiting acknowledgment, an 800 ms marker
introduces five groups of 100 ms flashes. Groups start 1.6, 4.0, 6.4,
8.8 and 11.2 seconds after marker onset. The frame repeats every 15 seconds
only while waiting. Save and overflow indications have priority.

| Group | Interpretation |
| --- | --- |
| 1 | 1 means core 1 did not reach the offer check. 2 means it did, with zero idle samples. 3, 4, 5 or 6 mean peak runs of 1–127, 128–1023, 1024–8191 or 8192–32767 samples. |
| 2 | Subtract one. Bits 2, 1 and 0 are the most frequently sampled /WE, /OE and GP26 levels respectively. One blink means all low. Eight means all high. |
| 3 | Number of distinct combinations sampled by core 0. |
| 4 | Completed read drives during the observation window. |
| 5 | Accepted byte writes since console boot through the end of the window. |

For groups 4 and 5, counts of 1–5 mean zero, 1–31, 32–255, 256–4095
and 4096 or more events. A write during an offer normally triggers retry,
so the cumulative write count provides context across attempts. Core 0
samples sparsely and can miss short pulses. Core 1 records the peak at
the next non-read offer check. Instrumentation adds polling overhead.
Counts are diagnostic evidence, not calibrated elapsed time or proof
that a different idle condition is safe. A silent LED alone is inconclusive.

## Build and results

Working tree based on c4fa7a2. Use the existing SDK and toolchain.

```
cmake -S code -B .build/phase5c5b -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_WATCH45=ON
cmake --build .build/phase5c5b
python tests/run.py .build/phase5c5b/CPAK2040-v02-phase5c5b-watch45.elf --batch
.build/watch45.exe .build/5c5-recheck-95de19d9.bin
```

- PASS build, 45,324 bytes text, 0 data, 146,808 BSS. Static total
  192,132 of 270,336 SRAM bytes before stacks and overhead. UF2 ends at
  0x1000B200 exclusive below limit 0x10040000. Disassembly shows serve
  at 0x20009970 without calls, read counter after GPIO output disable,
  and BOOTSEL and flash routines in SRAM.
- PASS host suite, LED frames across wrap, offer receipt and peak tests,
  simulated archived saves and handoff, Quake II replay on 528 schedules
  per valid window. The pre-navigation archive CRC32 is 95DE19D9.
- PASS authorized UF2 copy and bootloader disconnect. RPI-RP2 does
  not identify the individual board.
- PASS runtime USB readback on E66540F0A3599F2B, F03P09. Two identical
  flash reads matched the reported CRC32 B3EB54A9 and all 178 UF2 pages.
  All 45 MPK views matched the flash slices and previous archive. Only
  the selection sector changed from 0x40000 onward. Both journals were
  clean. Host simulation on `.build/5c5b-before-b3eb54a9.bin` passed,
  including P09 wrap to F03P01 under simulated idle.
- PASS LED report in VID_20261231_161505.mp4. Local 30 fps analysis
  found markers near 8.57, 23.57 and 38.57 seconds. Both complete
  frames show 2 / 1 / 1 / 1 / 4. These repeat one frozen observation.
  Core 1 received the offer with zero qualifying idle samples recorded.
  Core 0 saw only GP26, /OE, /WE = 000. No completed read drives in
  the window. 256–4095 accepted byte writes since boot, not a count
  of flash saves. FAIL live handoff under this menu condition.
  The trace does not prove all-low is safe during arbitrary traffic.
- PASS delayed switch and cold selection retention in
  `VID_20261231_163053912.mp4`. Markers at 31.83 and 46.83 seconds
  repeated 2 / 1 / 1 / 1 / 4. One destination pulse at 60.03 seconds
  followed about 30.2 seconds after the inferred offer. Three slow
  pulses starting at 105.57 seconds and one fast at 107.67 confirm
  F03P01. The tester reported the Rumble Pak prompt at the switch.
  The camera shows the controller. The prompt and electrical transition
  were not measured directly. Initial fast pulses overlap busy lighting.
  Menu switching remains unreliable. A queued switch may complete much
  later without another tap.
- NOT RUN electrical timing, recovery or rollback.
- Artifact `artifacts/CPAK2040-v02-phase5c5b-watch45.uf2` SHA256
  `FA9387DF49C658C48116667592F25F4874C50DE237FD5F0A1862E6DD34C16792`.
