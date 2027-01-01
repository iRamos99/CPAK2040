# Phase 5C.2 — Quake II session test

Use the exact [5C.1 volatile emulator](phase-5c1.md) on the assembled
original Pico. Never use the 5B.4 fixture master on a controller.
The 768 ns fixture check stopped before driving. Controller turnaround
and electrical release remain unverified. A functional pass cannot
establish absence of electrical contention.

## Preflight

- PASS archived capture `Capture-E66540F0A3599F2B-20261230-152034-be9836`.
  F01P01 selected. Full flash SHA256 matched the manifest, CRC32 834B9040.
  All 45 file hashes and corresponding 32 KiB flash slices matched.
  This checks the archive only. RPI-RP2 does not identify the unit.
- PASS 5C.1 artifact hash matched the fixture image. ELF end 0x10002c58,
  padded UF2 end 0x10002d00 below 0x10060000. No provisioning.
- PASS approved 5C.1 UF2 transfer to the user-identified assembled
  original on D:. RPI-RP2 disconnected after the copy. No independent
  runtime readback is available in this image.

## Console results, 2026-12-31

The tester used Quake II on a physical N64 with the assembled original
Pico and the volatile 5C.1 image. The tester's report and sampled frames
from `VID_20261231_092457.mp4` document one powered session.

| Check | Result | Evidence |
| --- | --- | --- |
| Start held at boot | PASS | Empty Pak, 123 free pages at 00:12 |
| First Save Setup | PASS | Note creation prompt at 00:59, tester confirmed creation |
| Load Setup | PASS | Tester switched Stereo on, selected Load Setup at 01:15 and found Stereo off at 01:22 |
| Update and reload | PASS | Tester saved minimum Music, raised it to maximum (01:52) and loaded the saved minimum (02:09) |
| Delete and reclaim all 123 pages | PASS | The tester confirmed 123 free pages immediately after deletion, before recreating the save or cycling power |
| Cold start clears the note | PASS | In a follow-up test, the tester recreated the save, power-cycled the console and found the Pak empty |

No bus trace or pad timing was recorded. Flash persistence, bank isolation
and the assembled clone remain untested in this session.

## Experimental procedure

Proceed only with explicit approval for the unresolved timing risk.
Keep USB entirely disconnected during controller use. With console
power off, use one controller in port 1 and the original assembled
CPAK. Leave BOOTSEL alone. Stop on steady LED, controller malfunction
or a repair prompt. Do not choose Repair. Record the message and LED
behavior. Power off before changing connections.

1. Hold Start at power-on. Check the manager for an empty Pak and
   record free pages if displayed (123 expected). No folder blinks.
2. If recognized, exit the manager and open Options. Save Setup with
   a distinctive setting. Accept creation of a disposable note only.
3. Change that setting without saving, then Load Setup and verify the
   saved value returns. Keep power on between save and load.
4. Inspect the note through the in-session manager if available. Delete
   it, verify removal, then recreate it before the cold-start test.
5. After activity finishes, power off and restart holding Start.
   The note should be gone. Reset always rebuilds the synthetic Pak.

One pulse indicates a sampled read, two a write request. A steady LED
flags possible overlap and does not disable the emulator. After separately
approved normal firmware restoration, compare all packs and selection
against the archive before any push.
