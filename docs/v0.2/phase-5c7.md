# Phase 5C.7 assembled clone C1

Board 50552078C0C8879C only. The UF2 differs from the tested original
5C.5C build only in the build name and board ID. Keep the 62.5 MHz QSPI
clock and the same live navigation, selection checks and save journal.

```
cmake -S code -B .build/phase5c7 -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_CLONE_C1=ON
cmake --build .build/phase5c7
python tests/run.py .build/phase5c7/CPAK2040-v02-phase5c7-clone-c1.elf --batch
```

- PASS working tree c4fa7a2. Text 44,564, data 0, BSS 146,724.
  Static 191,288 of 270,336 bytes before overhead. SRAM serve at
  0x200096A0 has no calls. UF2 ends at 0x1000AF00 below 0x10040000.
- PASS archived capture 50552078C0C8879C-20261230-141430-5c19d6,
  SHA256 and CRC verified, 45 images matched Pico C1. RPI-RP2 hides
  the individual board identity and does not expose a current snapshot.
- The archive initially failed console open because its selection sector
  was erased. USB navigation defaults to F01P01. A short tap and five
  seconds on standalone USB establishes F01P02 before console use.
  PASS host replay with this step, no Pak changes, strict console open,
  simulated save and captured 5A.3 traffic tests.
- PASS authorized transfer and bootloader disconnect.
  Artifact `artifacts/CPAK2040-v02-phase5c7-clone-c1.uf2` SHA256
  `88A4BC978268A75AF48A84CD03553818CDE99EE148BA841E17E09FBECCF09228`.
- PASS USB readback on 50552078C0C8879C with F01P02 selected.
  Both flash reads matched CRC32 FE3DEB97 and all 175 firmware pages.
  Only selection sector 0x97000 changed above the firmware reservation.
  All 45 MPK views matched flash and the prior archive. F01P02 was empty.
  Host replay on `.build/5c7-before-fe3deb97.bin` passed strict console
  open, isolated simulated save and simulated switch to F01P03.
- FAIL first console startup. Tester reported no LED and a repair prompt.
  Normal PC boots were intermittent. After a ten-second disconnect the
  tester observed no startup light and Windows showed no mounted volume.
  Deliberate BOOTSEL entry mounted RPI-RP2. The separate RP2 Boot
  interface reported a Windows driver error. Post-test flash readback
  is BLOCKED. Preserve the pre-test capture. Cause remains unknown.
- NOT RUN clone console save, live switching, cold retention and recovery.
  Disconnect USB before installing in a powered-off controller.
  Wait for steady save lighting to finish before power off.

## 5C.7A USB-only diagnostic

Do not install in a controller. Normal USB startup exposes a serial port
instead of CPAK46USB. One long light marks main entry, a shorter one
follows board ID acquisition. After two scans, one periodic short blink
means no detected fault. Repeating groups of 2, 3, 4 or 5 indicate clock,
board ID, metadata or changing flash reads respectively. The LED can
remain dark for several seconds while uncached scans run.

```
cmake -S code -B .build/phase5c7a -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_C1_CHECK=ON
cmake --build .build/phase5c7a
python tests/run.py .build/phase5c7a/CPAK2040-v02-phase5c7a-check.elf
```

- PASS host suite and authorized transfer on working tree c4fa7a2.
  Text 35,336, data 0, BSS 3,648. Static RAM estimate 38,984 of
  270,336 bytes before overhead. UF2 end 0x10008B00 below 0x10040000.
  No flash_range_erase, flash_range_program or bus server in the ELF.
- PASS COM8 reports 2–5 on 50552078C0C8879C at 125 MHz, F01P02,
  valid metadata, no faults. CRC32 full flash 25556EFA matched the
  pre-console image with the new UF2 overlaid and programmed sectors
  erased first. CRC32 from 0x40000 was 447DD447 and all Paks together
  6028F584, both matching the pre-console backup.
- PASS tester observed the expected LED sequence on all five USB cold
  starts (about 15 seconds connected, 5 seconds disconnected). Long
  then short startup pulses, single status pulses near 9 and 14 seconds.
  No serial port was present at follow-up. These are LED observations.
  Divider 4 gives 31.25 MHz QSPI. Both clocks and application workload
  differ from 5C.7, so this does not isolate the startup failure.
- Artifact `artifacts/CPAK2040-v02-phase5c7a-check.uf2` SHA256
  `35888B59B69CDD04A2507399698C2D75C73B31940A348E5C536D048323F94A38`.

## 5C.7B assembled C1, USB only

Keep the board outside the controller. The first 500 ms pulse precedes
the experimental 250 MHz overclock at unchanged voltage. The 250 ms
pulse follows the switch attempt and board ID read. Check serial for
actual configured frequency and faults. Divider 8 gives 15.625 MHz flash
at 125 MHz startup and 31.25 MHz at 250 MHz. Only the steady flash rate
matches 7A. Repeat five USB cold starts and compare serial checksums.

```
cmake -S code -B .build/phase5c7b -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_C1_FAST_CHECK=ON
cmake --build .build/phase5c7b
python tests/run.py .build/phase5c7b/CPAK2040-v02-phase5c7b-check.elf
```

PASS host suite on c4fa7a2 working tree. Divider 8 accepted and 4
rejected. UF2 ends at 0x10008E00 below 0x10040000. Text 36,352,
data 0, BSS 3,648. Estimated static RAM 40,000 of 270,336 bytes.
No erase/program or bus server symbols. Predicted CRC32 after overlay
on 7A with sector erase is 2CF92BD4, protected 447DD447, Paks 6028F584.
PASS authorized transfer and initial USB startup on 50552078C0C8879C.
COM8 passes 2–4 reported 250 MHz, F01P02, valid metadata, all three
predicted checksums and zero faults.
PASS five of five USB cold starts by tester observation. Long then short
startup pulses followed by single pulses near 6, 9, 12 and 15 seconds.
Status follows each checksum pass starting with pass two. Faster CPU
execution shortens this interval. No serial port appeared at follow-up,
so the cold-start checks establish LED behavior only.
Artifact `artifacts/CPAK2040-v02-phase5c7b-check.uf2`
SHA256 `E0966694DD9E87B71C2D7B39314D89EDAE223026FE8D866063B90760031575D3`.

## 5C.7C full firmware on assembled C1

```
cmake -S code -B .build/phase5c7c -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_C1_DIV8=ON
cmake --build .build/phase5c7c
python tests/run.py .build/phase5c7c/CPAK2040-v02-phase5c7c-clone-c1.elf --batch
```

PASS build and host suite on c4fa7a2 working tree. Compared with 5C.7,
only the boot2 divider, its checksum and the project name changed.
250 MHz CPU, divider 8, 31.25 MHz runtime QSPI. Text 44,564 bytes,
BSS 146,724, static RAM estimate 191,288 of 270,336. UF2 ends at
0x1000AF00 below 0x10040000. PASS authorized transfer and bootloader
disconnect. Expected full CRC32 E87BDC67 with F01P02 unchanged.
Artifact `artifacts/CPAK2040-v02-phase5c7c-clone-c1.uf2` SHA256
`6B8815746A3DA9F71A40657EFDE63EA8283FB7838500837406268A82345DB432`.
PASS F01P02 startup and CPAK46USB on 50552078C0C8879C. Both 2 MiB
reads matched the expected image byte for byte (CRC32 E87BDC67).
All 45 MPK views matched the archive.
FAIL USB cold starts, 2/5 normal per tester. Longer powered intervals
seemed to help but remained inconsistent. PASS subsequent mounted
readback, both complete reads matched E87BDC67 byte for byte and all
45 MPK views matched. Console NOT RUN. Keep console testing paused.
The 4.9 Test A record confirms onboarding on this serial. Repeated
cold boots were recorded for a separate clone. A useful next comparison
is the original runtime-only Test A UF2 on this assembly under identical
power cycling. Do not reprovision.

## 5C.7D archived USB baseline

PASS approved runtime-only transfer to RPI-RP2 and bootloader disconnect.
Used the exact Phase 4.9 Test A artifact (SHA256 starting 445C9FC0),
without provisioning. Verified against its ELF with divider 4 and the
stricter 0x40000 boundary. UF2 ends at 0x1000A500. The 5C.7C backup
matched E87BDC67 and the protected bytes matched the earlier archive.
Expected full CRC32 after installation is 4D279309 with unchanged selection.
PASS tester reported 10/10 USB cold starts under the 15 seconds powered,
5 seconds disconnected procedure. PASS subsequent USB readback on
50552078C0C8879C, F01P02. Both 2 MiB reads matched the predicted image
byte for byte (CRC32 4D279309). All 45 MPK views matched the backup.
Local capture `.build/5c7d-4d279309.bin`. USB only.

5C.7C passed 2/5 versus 10/10 here. Both firmware and flash divider
changed. Proposed 5C.7E keeps the full 5C.7C build and divider 8,
adding only a 650 ms wait before the 250 MHz switch to reproduce the
5C.7B startup interval. Repeat ten USB starts before console testing.

## 5C.7E delayed clock switch on assembled C1

```
cmake -S code -B .build/phase5c7e -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_C1_DELAY=ON
cmake --build .build/phase5c7e
python tests/run.py .build/phase5c7e/CPAK2040-v02-phase5c7e-clone-c1.elf --batch
```

PASS build and host suite on c4fa7a2 working tree. Same settings as
5C.7C plus a silent 650 ms wait at main entry before switching clocks.
ELF confirms wait before PLL change and call-free SRAM serve at
0x20009720. Text 44,696, BSS 146,724, static RAM estimate 191,420
of 270,336 bytes. UF2 ends at 0x1000AF00 below 0x10040000.
PASS backup checks and authorized transfer. Bootloader disconnected.
Artifact `artifacts/CPAK2040-v02-phase5c7e-clone-c1.uf2` SHA256
`9F0A14717426F66ACCD856FEB491A234628FA1A1EB694D574DB1D3B012AB7264`.
PASS replacement cable readback on 50552078C0C8879C, F01P02.
Both 2 MiB reads matched the predicted image byte for byte (CRC32
E01EBAAE). All 45 MPKs matched. Local capture `.build/5c7e-e01ebaae.bin`.

- FAIL original USB-C cable. Tester reported a failed sixth start.
- PASS replacement USB-C cable. Tester reported 10 consecutive
  successful starts on the same firmware.

The delay alone did not eliminate failures. Cable, connector contact and
power delivery remain possible factors. These runs do not isolate the
cause or establish reliability on controller power. Keep C1 experimental.

PASS Quake II console detection, save and load per tester, no repair
prompt. The report repeated F01P02. Post-console comparison against
E01EBAAE showed only F01P02 and F01P03 changed among 45 Paks.
Each contained one NQ2E52 note on pages 5–7 with matching inode copies.
F01P03 selected. Only selection sector 0x97000 changed outside the Paks.
Journal clear. Two host reads matched CRC32 03A75220 and all 45 MPK
views matched flash. Local capture `.build/5c7e-console-03a75220.bin`.
PASS tester confirmed cold loads across Quake II, THPS2 and Wipeout 64
and live switching. Exact console boot count unspecified. PASS subsequent
USB comparison against 03A75220. Two reads matched CRC32 72632155,
all 45 MPK views matched, journal clear, F01P09 selected. Only the
selection sector changed outside Pak storage. Capture
`.build/5c7e-console-72632155.bin`.

- F01P02 remained unchanged. F01P03 retained the exact Quake II note
  and gained a 27-page THPS2 note with identical payload to F01P04.
  The tester confirmed saving to both Paks intentionally.
- F01P04 gained THPS2. F01P09 gained THPS2 (27 pages) and Wipeout 64
  (6 pages). The other 42 Paks were unchanged.

PASS Pak isolation for this run. All three changed Paks were intended
destinations. USB startup reliability remains unresolved. Keep C1
experimental and recommend the original non-W Pico.

## Proposed reversed fixture, NOT RUN

After approval and identity checks, replace spare clone 50552078B0BD381C
tester first with 5C.1 volatile emulator, then install 5B.4 tester on
spare original E66540F0A363662C. Never connect both USB cables on shared
VSYS. Run from original Micro-USB alone so clone VBUS stays low.
Use tools/bus-test.ps1 with -ExpectedId E66540F0A363662C. Verify idle
levels and CAL again because pull-ups now sit at the tester end.
Run SLOW, MID, FAST, REPLAY and OBS. Check release margin before TURN.
Target two STRESS runs on each of five cold boots. Stop on any failure
or latched overlap LED. This exercises the spare clone SRAM path only.
