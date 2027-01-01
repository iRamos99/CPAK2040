# Phase 5B.4 fixture calibration

On 2026-12-31 the spare USB-C clone 50552078B0BD381C moved from CPAK-MASTER-2 to CPAK-MASTER-3 via software BOOTSEL. The spare original E66540F0A363662C kept its volatile SRAM emulator. Only the clone used USB. The fixture retained 2 kΩ on GP27, 680 Ω on each data line and 10 kΩ control pull-ups.

## Decision

Keep the 1016 ns turnaround check and 1048 ns drive point for this fixture. At 768 ns the tester aborted before writing because D0 was high (mask 01, trial 0). Even with the emulator deselected, D0 took 784–800 ns to discharge after FF in all 64 trials. The fixture alone can cause this failure. D7 reached 768 ns on emulator reads and never exceeded it in CAL. Its earlier failure in 5B.3 remains unresolved.

Console deployment remains blocked pending independent measurements of controller sampling, bus release and turnaround with an OEM Pak. Weak bias crossing a digital threshold includes wiring, propagation and synchronizer effects. The two drivers sit at opposite ends of the wiring. Paired differences of 32–64 ns at the median cannot establish exact high-impedance timing.

## Method and results

CAL pairs local release at the rising edge of a 984 ns /OE marker with local release delayed 256 ns and a selected emulator read. /CE stays high for local trials and /WE remains high. PIO and DMA sample 512 words every 16 ns per window. The table measures time from sampled /OE rise to stable opposite bias, with pull-up for 00 and pull-down for FF.

- PASS two CAL runs, 384 windows. All 1024 injected delays measured 240–272 ns within the 256 ± 32 ns acceptance range.
- PASS FAST six full 32 KiB patterns at 984 ns, REPLAY individual Quake II operations and STRESS 32 rounds, 2,097,152 transfers without mismatch.
- PASS OBS sampled /OE low for 992 ns, data valid at 208/240 ns and bias restored at 624/832 ns for 00/FF respectively.
- PASS TURN at 1016 ns check and 1048 ns drive, separately 528 ns from write rise to read fall. FAIL at 768 ns as described above.
- NOT RUN N64 gameplay and persistence.

```text
CPAK-MASTER-3 50552078B0BD381C 64 trials per polarity, ns min/median/max
00 local, emulator, paired difference, injected delay, local/emulator >768 counts
D0 576/576/576 624/640/656 48/64/80 256/272/272 0 0
D1 512/512/528 560/576/592 48/64/80 256/272/272 0 0
D2 480/480/480 528/544/544 48/64/64 256/256/272 0 0
D3 480/480/480 528/544/544 48/64/64 256/256/272 0 0
D4 480/480/496 528/544/560 32/64/80 256/272/272 0 0
D5 480/480/480 528/528/544 48/48/64 256/256/256 0 0
D6 496/496/496 544/560/560 48/64/64 256/256/256 0 0
D7 528/528/528 576/592/608 48/64/80 256/272/272 0 0
FF local, emulator, paired difference, injected delay, local/emulator >768 counts
D0 784/800/800 816/832/848 16/32/48 240/240/256 64 64
D1 672/672/672 688/720/736 16/48/64 240/256/256 0 0
D2 624/624/624 656/672/688 32/48/64 240/256/256 0 0
D3 608/608/624 640/672/688 32/48/80 240/256/272 0 0
D4 624/624/624 656/672/688 32/48/64 256/256/256 0 0
D5 608/608/608 640/656/672 32/48/64 256/256/256 0 0
D6 640/640/640 672/688/704 32/48/64 256/256/256 0 0
D7 704/704/704 720/752/768 16/48/64 240/240/256 0 0
```

## Reproduction

SDK 1.5.1 and Arm 13.2.Rel1. Build and host tests passed. Run serial commands only on the isolated fixture with the approved tester installed.

```powershell
cmake -S code -B .build/phase5b4 -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_BUS_TEST=ON
cmake --build .build/phase5b4
python tests/run.py .build/phase5b4/CPAK2040-v02-phase5b4-master.elf --batch
./tools/bus-test.ps1 COM6 CAL | Tee-Object .build/54cal.log
foreach ($stage in 'FAST','REPLAY','OBS','TURN','STRESS','CAL') {
    & ./tools/bus-test.ps1 COM6 $stage | Tee-Object ".build/54-$stage.log"
}
python tools/calibration.py .build/54cal.log .build/54-CAL.log
```

ELF ends at 0x10009b14. Text 39,700 bytes, data 0, BSS 5,708. RAM image through BSS occupies 44,652 bytes before stack and heap. UF2 spans [0x10000000, 0x10009c00), below 0x10060000. No flash erase/program symbols.

`artifacts/CPAK2040-v02-phase5b4-master.uf2` SHA256 `9437DE863DA05295558BD5AE31AED0B5F80009C14BFF824DDCA7AD0DE20CFA7D`.
