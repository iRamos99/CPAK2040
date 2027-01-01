# Phase 5C.5C stable all-low handoff

The tester repeated the [5C.5B](phase-5c5b.md) delay from F03P01 to
F03P02 at the same Quake II Rumble Pak prompt. USB confirmed F03P02.
Two reads matched and all 45 MPKs were unchanged. Only selection sector
0x97000 differed. Backup .build/5c5c-preflash-b3eb54a9.bin.

Experimental original-only build. Core 1 retains the both-strobes-high
rule and alternatively counts 32,768 consecutive identical bus samples
with all three controls low. Address or data changes restart the low run.
Runs never combine. Reads reset qualification and a new write rejects
the offer. No timeout forces acceptance. No journal or USB changes.

```
cmake -S code -B .build/phase5c5c -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_IDLE45=ON
cmake --build .build/phase5c5c
python tests/run.py .build/phase5c5c/CPAK2040-v02-phase5c5c-idle45.elf --batch
.build/idle45.exe .build/5c5b-before-b3eb54a9.bin .build/traces/Trace-E66540F0A3599F2B-h7qcc1yg/TRACE.BIN
```

- PASS working tree c4fa7a2, text 44,564, data 0, BSS 146,724.
  Static 191,288 of 270,336 SRAM bytes before overhead. SRAM serve
  at 0x200096A0 has no calls. UF2 exclusive end 0x1000AF00 below 0x10040000.
- PASS host suite, simulated low-idle wrap, final-sample write rejection,
  three short prompt windows at 528 polling schedules each. These windows
  test interruption and retry. They cannot establish sustained menu levels.
- PASS approved transfer and USB readback on E66540F0A3599F2B, F03P02.
  Two identical reads matched CRC32 1E410E4E and all 175 firmware pages.
  All 45 MPK views matched and bytes from 0x40000 onward were unchanged.
  Baseline .build/5c5c-before-1e410e4e.bin.
- PASS tester reported two live Quake II menu switches from F03P02
  to F03P03 and then F03P04, with three and four fast blinks and
  power cycles between tests and after the second switch.
- PASS USB readback confirmed F03P04 on E66540F0A3599F2B. Two full
  reads agreed. All 45 MPK views matched their unchanged flash slices.
  Only sector 0x97000 differed in a byte comparison. Both captures have
  CRC32 1E410E4E despite the selection change. Keep the separate
  post-test capture .build/5c5c-after-1e410e4e.bin.
- PASS Quake II save isolation across a switch and reboot. The tester
  saved Stereo OFF on F03P04, switched, then rebooted before saving ON
  on F03P05. Two USB reads agreed, F03P05 selected. Only sectors
  0x97000, 0x140000 and 0x148000 changed. All 45 MPK views matched
  flash. Both NQ2E52 notes use pages 5–7 with matching allocation
  mirrors and valid allocation checksums. Payload differences at byte
  offsets 3 (0x98 to 0x99) and 138 (0 to 1) only. Local capture
  .build/5c5c-isolation-ffad2f5b.bin.
- PASS tester reported navigating across folders from F03P05 to F03P04
  and loading Stereo OFF in Quake II without rebooting.
- PASS same-session save targeting. The tester switched from F03P04 to
  F03P05, loaded Stereo ON, saved minimum Music without rebooting and
  confirmed retention after power cycling. Two USB reads agreed with
  DEVICE.BIN (F03P05, CRC32 0E0D40D9). All 45 MPK views matched flash.
  Compared with the isolation capture, only F03P05 changed. The three
  changed bytes were at note offsets 2, 3 and 136 (0xCC to zero at 136).
  Allocation mirrors and checksum passed. The other 44 Paks and all
  non-Pak bytes matched. Capture .build/5c5c-livesave-0e0d40d9.bin.
- NOT RUN electrical timing, physical recovery or rollback.
  To repeat the original test from F03P02, safely eject and
  disconnect USB before installation. At a quiet Quake II menu
  tap once from F03P02. Expect three fast blinks before gameplay. Do not
  queue more taps or save. Wait for busy to clear and five seconds after
  feedback before power off. Check cold startup for F03P03.
- Artifact artifacts/CPAK2040-v02-phase5c5c-idle45.uf2 SHA256
  7E55B835839293E3DFCF06697923D5604036AA16FC31B21CE9841AFA93FE58F9.
