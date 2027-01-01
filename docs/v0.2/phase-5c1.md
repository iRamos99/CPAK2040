# Phase 5C.1 — Volatile SRAM activity monitor

Target the original RP2040 Pico. This development image boots a new empty
32 KiB Pak with 123 free pages and 16 note slots on every reset. It has
no access to the 45 saved packs, persistence, navigation or USB stack.
USB power on the original leaves the bus idle. Never connect USB to
a board installed in a controller.

Core 1 runs the [5B service loop](phase-5b.md). Core 0 samples the shared
SIO output enable register immediately before and after a GPIO input read.
It controls only GPIO25. Events during a 500 ms display interval are
combined for the next interval, with write requests taking priority.

| LED | Observation |
| --- | --- |
| Off | Idle, USB powered or no activity sampled |
| One 80 ms pulse | Selected read with data outputs enabled |
| Two 80 ms pulses separated by 80 ms | Selected write request, acceptance unconfirmed |
| Steady until reset | Data output enables observed either side of a low /WE sample. Stop the test and power down. |

The alert is a warning only. It stops the monitor while core 1 continues.
Polling can miss brief events. Neither the alert nor the LED pulses
measure pad release, controller sampling time or successful saves.

## Build and checks

Use the [development environment](../development.md) with SDK 1.5.1 and
Arm 13.2.Rel1. Keep the 5B build separate for disassembly comparison.

~~~powershell
cmake -S code -B .build/phase5c1 -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_SRAM_ACTIVITY=ON
cmake --build .build/phase5c1
python tests/run.py .build/phase5c1/CPAK2040-v02-phase5c1-volatile.elf --batch
.build/sram_bench.exe .build/traces/Trace-E66540F0A3599F2B-h7qcc1yg/TRACE.BIN
~~~

- PASS at c4fa7a2 plus local diagnostics. Host suite, LED predicates,
  incompatible unified USB configuration rejection and archived Quake II
  Retry/Repair write predicate replay across 528 schedules per valid window.
- PASS 5B rebuild and 5C.1 binary comparison. The 256-byte serve routine
  at 0x20002690 differs only by the relocated RAM pointer 0x20002dd4.
  Core 0 now runs concurrently, so repeat bench timing checks.
- PASS text 11,352 bytes, data 0, BSS 35,976 bytes. No flash erase/program
  or TinyUSB device symbols. ELF ends at 0x10002c58. Padded UF2 spans
  [0x10000000, 0x10002d00) below 0x10060000.
  SHA256 1071424A19ACDA397C0CE5C6CCFA330575F37A52926F966A48CB7815CA526F33.

## Hardware sequence

1. PASS. After separate transfer approval, use only the spare original
   E66540F0A363662C as the emulator. Preserve the clone's 5B.4 tester.
   Follow the existing [fixture power and wiring procedure](phase-5b2.md).
   Restore the 5B bench image only with approval.
2. PASS at the retained timing. With only clone USB-C attached, confirm CPAK-MASTER-3 and
   50552078B0BD381C. Run FAST, REPLAY, OBS, TURN, STRESS and CAL as in
   [5B.4](phase-5b4.md). Record LED activity. Stop on a steady LED,
   mismatch or regression. Keep the 1016 ns check and 1048 ns drive point.
3. BLOCKED. Independent electrical timing margin remains unresolved.
   The fixture weak pulls cannot establish high impedance. Before console
   installation review timing evidence, verify the assembled original's
   backup and obtain explicit approval. Keep the fixture separate.
4. NOT RUN. With one controller and Quake II check recognition first.
   Stop on Repair. Create a disposable Save Setup, change settings and
   Load Setup in the same session. Check deletion, then recreate the
   note before cold boot to verify that reset clears it.

## Fixture results, 2026-12-31

The user identified the spare original by its Micro-USB connection.
The ROM volume on D: reported RPI-RP2 without an individual serial.
The approved UF2 copy completed and the volume disconnected.
After switching to clone-only USB-C power the original LED was off.
COM6 reported CPAK-MASTER-3 50552078B0BD381C.
The user observed blinking during the tests and an unlit LED afterward.
No steady warning was reported. Individual pulse counts were not verified.

~~~powershell
./tools/bus-test.ps1 COM6 ID
foreach ($stage in 'FAST','REPLAY','OBS','TURN','STRESS','CAL') {
    & ./tools/bus-test.ps1 COM6 $stage | Tee-Object ".build/5c1-$stage.log"
}
python tools/calibration.py .build/5c1-CAL.log
~~~

- PASS FAST six 32,768-byte patterns at 984 ns, REPLAY individual
  Quake II operations and STRESS 32 rounds of 65,536 transfers each.
- PASS OBS sampled /OE low for 992 ns. Both 00 and FF were valid after
  224 ns. Bias returned after 640 and 832 ns respectively.
- PASS TURN 1016 ns check with 1048 ns drive. Separately passed 528 ns
  write-to-read with a 2008 ns check.
- FAIL at 768 ns. Trial zero returned mask 0x81 (D0 and D7), so TURN
  skipped the write as designed. This also occurred in 5B.3.
- PASS CAL 32 trials per polarity. Following FF, D0 took 800 ns locally
  and 832–864 ns remotely. D7 took 704–720 ns locally and 736–768 ns
  remotely. These are digital thresholds and cannot rule out contention.
