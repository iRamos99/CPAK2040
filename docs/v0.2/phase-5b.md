# Phase 5B · Volatile 32 KiB SRAM bench candidate

**BLOCKED for console installation.** The [passive study](phase-5a2.md)
requires independent timing evidence. A passive Pico cannot determine
the controller sampling deadline or the OEM data bus release margin.
Before console use, establish those limits from an independent reference
and measure the candidate on an isolated bus fixture. Check assertion to
valid data, control release to high impedance, address changes, back-to-back
reads and read/write turnaround against the controller's earliest drive.
Measure output enable or use a suitable high-impedance measurement method.
A steady digital level does not demonstrate release. The CPU can see a
change after its final check and briefly enable outputs on a stale read.
Stop on overlap or unknown margin. No hardware changes are authorized.

## Candidate behavior

Original Pico r1 with the upstream GPIO mapping. 250 MHz system clock,
62.5 MHz QSPI. USB power leaves the bus idle with no mounted volume.
Core 0 creates a synthetic single-bank image with four ID copies, two
allocation tables, 123 free pages and 16 empty note slots. Core 1 owns
that image after launch. The solid LED indicates launch only. Both cores
disable interrupts during service. No navigation, BOOTSEL sampling,
USB stack, DMA, flash persistence or access to the saved packs.
Every reset loses all session data.

Selected reads require GP26 and GP27 low with GP28 high. The loop
preloads GP15–22 before enabling them, rechecks the address and controls,
then releases on a sampled address, control or VBUS change. Only those
eight output enables are touched by core 1. This differs from the
16c1cd8 output ordering to avoid driving the previous byte at read entry.

The archived Quake II prompt trace e96bdfd3… starts both first windows
with all three controls low at 0x0FFF. Upstream treats that as a write.
This experiment requires two matching selected samples with /OE high
and /WE low, then a sampled /WE rise at the same address outside a read.
The narrower filter can miss legitimate writes with overlapping strobes,
an early select release, insufficient stable samples or immediate turnaround.
The 984 ns Repair pulse at address zero carried 0x80. Its purpose remains
unknown. Retry had no selected write in the available data.

## Reproduction

Use the same Windows toolchain as 5A.3, SDK 1.5.1 and a separate build tree.

~~~powershell
cmake -S code -B .build/phase5b -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_SRAM_BENCH=ON
cmake --build .build/phase5b
$elf='.build/phase5b/CPAK2040-v02-phase5b-bench.elf'
python tests/run.py $elf --batch
.build/sram_bench.exe .build/traces/Trace-E66540F0A3599F2B-h7qcc1yg/TRACE.BIN
arm-none-eabi-size $elf
arm-none-eabi-nm $elf
arm-none-eabi-objdump -d --disassemble=serve $elf
~~~

Original and current HEAD c4fa7a2 with local diagnostic changes.
PASS 5A.3 guarded baseline rebuild with unchanged SHA256 dbb3c4e5…
and 29,680 bytes text, 185,544 BSS. PASS candidate build with no warnings.
Text 11,052 bytes, data 0, BSS 35,976, static total 47,028 before stacks
and heap. ELF end 0x10002B2C, padded UF2 [0x10000000,0x10002C00),
limit 0x10060000. The bench UF2 stays in the build directory.
serve at 0x20002570 has no calls. RAM image at 0x20002CB4.
No flash programming or erase symbols. PASS host suite, mixed unified
mode rejection and 528 fixed polling schedules per valid prompt window
(8–256 ns intervals with all sample phases). Replay exercises the write
predicate only. It does not simulate actual execution timing.

NOT RUN electrical validation, Quake II recognition, Save Setup and Load
Setup. After timing review, verified backup and explicit installation
approval, use only the original board with one controller. Never connect
USB while in the controller. First check recognition and free pages,
then create and reload a disposable setup in one powered session. Confirm
it disappears on cold start. Restore the normal runtime only after approval
and compare all 45 packs and selection to the verified pre-probe backup.
