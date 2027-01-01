# Phase 5C.3 — Isolated Quake II persistence

Experimental build for assembled original E66540F0A3599F2B only.
Use disposable settings. No navigation, BOOTSEL polling, USB disk,
Pack Manager access, selection changes or production pack writes.
Never attach USB while installed in a controller.

## Test procedure

1. USB alone gives one blink every two seconds for empty test space or
   two for a verified stored image. Rapid continuous blinking means stop.
   The runtime does not enumerate. Disconnect USB before console use.
2. With power off use port 1, one controller and Quake II. Start with
   the empty 123-page Pak. Stop on a repair prompt without choosing Repair.
3. Save Setup with Stereo OFF and Music at minimum. Accept note creation.
   Solid LED means pending or writing. Stay in a quiet menu until the LED
   goes dark, then wait another five seconds. Never interrupt a pending save.
4. Power off, cold boot and hold Start. Record the note and free pages.
   In Options change Stereo to ON and Music to maximum without saving.
   Load Setup and confirm both saved settings return.
5. Save different settings, wait as above, then cold boot and load again.
   Delete the note, wait again and cold boot to confirm 123 free pages.
   Three distinct commits exercise slot reuse. Game probes can also write.
6. If a rapid fault pattern appears, stop testing and report the last step.
   A fault halts further commits. If solid persists, leave power on and
   report it. No success is implied by an in-game message alone.

## Storage and concurrency

Offsets are relative to flash. Only [0x40000,0x52000) is assigned to
the test. A starts at 0x40000 and B at 0x49000. Each has a 4096-byte
metadata sector then a 32768-byte payload. Guarded by board ID, geometry
and a build limit of 0x40000. Empty slots initialize a synthetic Pak in
RAM. Valid generations alternate A/B. Program and compare the inactive
payload before publishing a 256-byte header with slot, generation and
CRCs. Recheck both slots and compare the bytes before acknowledging.
Skip an identical saved image. Reject unknown data, corruption, invalid
sequence and generation exhaustion. A torn write can block startup even
if the older slot survives. There is no automatic recovery or atomicity
guarantee. Do not erase or reprovision on failure.

Core 1 alone accepts bus writes. An odd/even sequence brackets each atomic
byte store. Core 0 waits five seconds after the last observed change,
copies atomic bytes and rejects a changing sequence. A later write stays
dirty after snapshot verification. Both service paths disable interrupts.
No core lockout. The 5C.1 activity monitor is replaced by save status.
The new barriers change write timing. Independent controller timing,
hardware writes during programming and electrical margins remain open.

## Build and verification

Use the [development environment](../development.md), SDK 1.5.1,
Arm 13.2.Rel1. Base and current HEAD c4fa7a2 plus local diagnostics.

~~~powershell
cmake -S code -B .build/phase5c3 -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_SRAM_PERSIST=ON
cmake --build .build/phase5c3
python tests/run.py .build/phase5c3/CPAK2040-v02-phase5c3-isolated.elf --batch
.build/sram_bench.exe .build/traces/Trace-E66540F0A3599F2B-h7qcc1yg/TRACE.BIN
~~~

- PASS host tests including interrupted writes, snapshot and commit races,
  corrupt and foreign slots, wrap, generation selection, mixed USB rejection
  and archived prompt predicate replay over 528 schedules per valid window.
- PASS build and image checks. ELF end 0x10003BA0, UF2 end 0x10003C00.
  Text 15,264 bytes, data 0, BSS 69,016. BSS ends at 0x20013E50.
  Copy-to-RAM serve at 0x20003390 has inline barriers and no calls.
  Flash erase/program at 0x2000351C/0x2000359C use ROM and SRAM boot2.
  Live Pak at 0x20003E04 and snapshot at 0x2000BE3C.
- PASS pre-probe archive CRC 834B9040, SHA256 and 45 image comparisons.
  The archived test range was erased. Approved RPI-RP2 transfer completed.
  User confirmed one repeated USB blink, verifying board ID and empty slots.
- PASS Quake II cold-start retention on the assembled original. The tester
  observed a steady LED during Save Setup. After a power cycle with Start
  held, the manager showed a three-page Quake II note. The game loaded
  the setup automatically. After changing settings without saving, the
  tester restored the saved settings with Load Setup. No retry or repair
  prompt appeared.
- PASS post-test USB status. The tester observed two short blinks every
  two seconds, indicating a valid stored image. This build does not expose
  the image for independent PC readback.
- PASS overwrite across restart. The updated setup survived a cold start.
- PASS deletion across restart. The tester confirmed all 123 pages were
  free after reboot. Two short USB blinks every two seconds still indicated
  a valid stored image. A formatted Pak with no notes is a valid image.
- The tester observed about 5–6 seconds of steady LED activity. This
  includes the five-second quiet period after the last observed write,
  snapshot processing and verification. Flash programming time alone
  was not measured.
- The Quake II single-Pak persistence tests are complete. Rollback and
  production pack readback remain NOT RUN.

Artifact `artifacts/CPAK2040-v02-phase5c3-isolated.uf2` SHA256
`44A157FF594DBBFC9B6885CA9AEFE6A166281D3FBC942EA70700C23076838476`.

For rollback, after separate approval use the verified 5C.1 image for
volatile testing or the compatible unified runtime after checking its
programmed range. Never run provisioning. Verify all 45 packs and selection
against the pre-probe backup on return to unified USB. The test data is
outside the production layout and may be overwritten by future firmware.
