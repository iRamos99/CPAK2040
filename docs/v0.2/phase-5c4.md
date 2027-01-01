# Phase 5C.4 — Console saves to the selected standard Pak

Experimental development image for assembled original E66540F0A3599F2B.
It uses the saved standard Pak directly. Console writes now modify real
pack data. The two 5C.3 test copies remain separate.

## First console check

1. Start from the verified F01P01 selection. Eject CPAK46USB, disconnect
   USB completely and power off the console before installing the Pak.
   Use one controller in port 1. Never connect USB in the controller.
2. Hold Start while booting Quake II. Expect 123 free pages. Stop on a
   repair prompt, rapid continuous flashing or controller malfunction.
   Do not choose Repair. No selection blinks or live BOOTSEL navigation
   on controller power.
3. Save Setup with identifiable settings. Solid LED means a save is
   pending or in progress. Wait until dark and allow another five seconds
   before powering off. If it stays solid, leave power on and report it.
4. Cold boot with Start. Check the three-page note and load the settings.
   Keep the note for readback. Wait for any save to finish before shutdown.
5. Remove the Pak with power off, connect USB alone, wait for startup
   and hold BOOTSEL once for two seconds. Leave CPAK46USB mounted.
   Avoid Push. Compare all 45 images to the baseline before pulling changes.
   Expect F01P01 alone to differ, with the same selection and layout,
   empty recovery area and a Quake II note visible in Pack Manager.

## Ownership and recovery

GP24 selects the power mode at startup. USB uses the existing unified
4.6 flow, including offline navigation and HID maintenance. Core 1 stays
parked. The console path never starts USB or samples BOOTSEL. Both modes
reuse the same two 32 KiB buffers on separate boots. Console startup
requires mirrored generation 1 metadata, standard units, a canonical
selection record and no pending USB batch. A bad selection cannot
authorize a fallback write. Revalidate the same bank and mapped range
on every commit. No migration, provisioning or formatting.

The 5C.3 sequence and immutable snapshot protocol remains in place.
After five quiet seconds, skip identical data. Otherwise write and
compare the pending image at [0x53000,0x5B000), then publish its 256-byte
record in the sector at 0x52000. Validate both CRCs, bank, offset and
payload before erasing the selected unit. Compare the full replacement,
then erase the record and payload. This adds flash wear and latency.
Do not interrupt writes.

A valid pending record can replay only at console startup for the same
verified selection. USB stays blocked while the area is occupied.
Unrecognized data, including a partial payload without a valid record,
can require manual recovery. Rapid flashing means stop and preserve the
device state. No power-loss atomicity guarantee. Do not reflash, provision
or push over a pending recovery. For rollback with clean recovery space,
verify backups and get separate approval for a compatible unified image
below 0x40000. Recheck all packs and selection after rollback.

## Build and results

Base and current HEAD c4fa7a2 plus local changes. Use the
[development toolchain](../development.md), SDK 1.5.1, Arm 13.2.Rel1.

~~~powershell
cmake -S code -B .build/phase5c4 -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_CONSOLE45=ON
cmake --build .build/phase5c4
python tests/run.py .build/phase5c4/CPAK2040-v02-phase5c4-console45.elf --batch
.build/console45.exe .build/Capture-E66540F0A3599F2B-20261230-152034-be9836/FLASH.BIN
.build/sram_bench.exe .build/traces/Trace-E66540F0A3599F2B-h7qcc1yg/TRACE.BIN
~~~

- PASS build, simulated ELF/UF2 overlaps and mixed provisioning rejection.
  Text 43,412 bytes, data 0, BSS 146,580 bytes. BSS ends at 0x2002DB3C.
  ELF end 0x1000A994. UF2 end 0x1000AA00 below 0x10040000.
  Core 1 serve at 0x200092C0 has the same 127 instructions as the tested
  5C.3 build with relocated RAM pointers. Both service cores disable
  interrupts. Flash erase/program at 0x200094B0/0x20009530, boot2 copy
  at 0x2000B088. Snapshot at 0x2001370C.
- PASS host suite including 45 destinations, archive simulation, invalid
  selection and layout, pending USB batch, failures and corrupt readback
  at five write stages, recovery and unified USB callbacks. Archived
  Quake II prompt replay passed 528 schedules per valid window.
- PASS approved transfer and USB readback. DEVICE.BIN identified the
  expected board and F01P01. Full flash CRC32 D3A5C53B matched the
  device report. All 170 UF2 payload pages matched. The layout,
  selection and all 45 packs matched the archived pre-probe capture.
  Both 5C.3 records passed header and image CRCs. Recovery space erased.
  Local baseline saved as `.build/5c4-before-console.bin`.
- PASS the tester reported completing the Quake II save and cold-load
  procedure without issues on the assembled original.
- PASS read-only CPAK46USB verification. Board E66540F0A3599F2B still
  selected F01P01. Full flash CRC32 CF394A4F matched DEVICE.BIN.
  All 45 MPK views matched their flash slices. Every byte outside
  F01P01 matched the baseline, including the other 44 packs, selection,
  layout and erased recovery area. Changed pages were 1, 2, 3 and 5.
- PASS the Pack Manager 4.9.1 dev OfflinePack parser and the independent
  Python reader identified one QUAKE II note (4E5132453532), three pages
  used and 120 free. The parser ran directly without opening the GUI.
  Local capture folder `.build/5c4-after-cf394a4f` contains FLASH.BIN
  and F01P01.MPK. No Pull or Push was performed.
- NOT RUN hardware recovery or rollback. Electrical margins remain
  unmeasured. Other selections have host coverage only in this phase.

Artifact `artifacts/CPAK2040-v02-phase5c4-console45.uf2` SHA256
`F8106DC2DAC7B82E4F3F94DAC3CECDA3BF1709AFFFE945EF57E9BBC0CBE42996`.
