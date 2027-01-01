# Phase 5B.3 · SRAM timing limits on the two-Pico fixture

## Scope and reproduction

Keep the [5B.2 wiring and power arrangement](phase-5b2.md), including
2 kΩ on GP27, 680 Ω on each data line and one USB-C cable. Only the
spare clone changes. Original Pico E66540F0A363662C retains the 5B
volatile image. No N64 or assembled CPAK is connected.

Use the existing Windows environment with Pico SDK 1.5.1, Arm GNU
13.2.Rel1, CMake and Ninja. CPAK_BUS_TEST now generates the 5B.3 image.

~~~powershell
cmake -S code -B .build/phase5b3 -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_BUS_TEST=ON
cmake --build .build/phase5b3
python tests/run.py .build/phase5b3/CPAK2040-v02-phase5b3-master.elf --batch
./tools/bus-test.ps1 COM6 ID
~~~

For a separately approved installation verify the clone ID 50552078B0BD381C
before using the BOOTSEL action. Check RPI-RP2 and transfer only
`artifacts/CPAK2040-v02-phase5b3-master.uf2`. Verify CPAK-MASTER-2
and the same ID on reconnect. The prior 5B.2 artifact and software
BOOTSEL are available for rollback. Do not provision either board.

~~~powershell
./tools/bus-test.ps1 COM6 FAST
./tools/bus-test.ps1 COM6 STRESS
./tools/bus-test.ps1 COM6 WIDTH
./tools/bus-test.ps1 COM6 TURN
./tools/bus-test.ps1 COM6 REPLAY
./tools/bus-test.ps1 COM6 FAST
~~~

WIDTH and TURN deliberately look for limits. Read the per-step results.
DONE PASS for these commands indicates a completed characterization
with a passing baseline. Individual narrower steps can still fail.

## Fixture results · 2026-12-31

- PASS FAST before and after characterization. Six full-memory patterns
  at nominal 984 ns. PASS REPLAY of the selected and deselected operations.
- PASS STRESS with 32 full writes and readbacks at 984 ns. An odd stride
  visits all addresses once per pass. Each round changes the starting
  address and data. 1,048,576 writes and 1,048,576 verified reads,
  zero mismatches. These use generous spacing between strobes.
- WIDTH isolates each strobe using 00 and FF with opposite weak bias.
  Short writes follow an opposite seed and use full-width readback.
  Six runs of 256 trials at each tested width gave the following limits.

| Strobe | Shortest tested PASS | Next tested FAIL | Mismatches across six runs |
| --- | ---: | ---: | ---: |
| Read /OE | 304 ns | 288 ns | 272 / 1,536 |
| Write /WE | 160 ns | 144 ns | 94 / 1,536 |

These are programmed clone-side widths at 125 MHz. They bracket observed
behavior at the chosen sampling point, with no guarantee at other loads,
addresses, clock phases, temperatures or voltages.

## Direction changes

PIO1 runs a selected read of FF, writes 55 or AA at the same address,
and immediately reads back. All strobes are 984 ns. It checks that
all eight weakly pulled-down inputs read zero before enabling the clone
outputs four ticks later. A nonzero sample skips the write and stops
that sweep. Each test varies one interval with the other held long.

- PASS all six runs down to 528 ns from /WE rise to /OE fall with the
  read-to-write check at 2,008 ns. No shorter write-to-read gap tested.
- PASS all six runs at the 1,016 ns check, with drive starting at
  1,048 ns and /WE rise to /OE fall held at 2,264 ns.
- LIMIT all six runs stopped at the first 768 ns check. Mask 0x81
  means D0 and D7 still sampled high. No write attempted at that step.

BLOCKED console timing sign-off. The 768 ns result measures the combined
effect of release, weak bias, wiring and input sampling. It cannot
distinguish residual charge from active drive or exclude brief contention.
Independent output-enable and controller timing measurements remain
necessary before enabling the candidate on a real controller.

## Build record

Original and current HEAD c4fa7a2 plus local diagnostics. The installed
5B.2 baseline reported CPAK-MASTER-1 and its archived UF2 SHA256 starts
405C27F0. PASS host suite including 32 stress permutations, timing
arithmetic, ELF and UF2 overlap rejection. Candidate text 37,740 bytes,
data 0, BSS 5,708 bytes. Static total 43,448 bytes before stacks and heap.
BSS ends at 0x2000A6CC. ELF end 0x1000936C. UF2 [0x10000000,0x10009400)
below 0x10060000. No flash erase or program symbols linked.
UF2 SHA256 5E05DF7ABBCDAA572D96D8C4A0FA5673568993F61B3E8100C1227C1543AEFD21.
Raw local run logs are in `.build/53-*.log`.
