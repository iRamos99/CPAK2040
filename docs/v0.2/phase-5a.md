# Phase 5A — CPAK2040 r1 bench check

Both assembled boards boot and indicate selection. Both gave a Quake II
repair prompt with standalone firmware. That firmware does not serve the
controller bus. Do not use Repair or format as a diagnostic.

## Reference and orientation

With console power off, fit the Nintendo Controller Pak to the same
controller. Check recognition in Quake II without changing any saves.
Decline repair or formatting. Record the result. Power down before removal.

For meter checks remove the CPAK from the controller and disconnect USB.
Never use USB while inserted. Keep the gold fingers at the top. Flip about
the vertical axis to change sides. Rotate both original Pico photos clockwise
90 degrees to match the clone photos.

- FRONT (Cable), logo side, fingers run 17 to 32 from left to right.
- Back (Z Trigger), Pico facing you, fingers run 16 to 1 from left to right.
- On the Pico side, USB at the bottom, count solder joints from the gold
  edge toward USB. L1–L20 correspond to physical pins 21–40. R1–R20
  correspond to pins 20–1. Probe the Pico pad itself to include the joint.

## Unpowered checks

Touch probes together and record lead resistance. Check ground against
supply (17 to 31). If resistance stays near the shorted-probe reading,
stop and investigate before applying power. A transient beep can occur.
For each row expect steady resistance close to the leads alone. Test each
listed contact individually. Recheck any open or unstable reading.

| Finger | PCB net | Pico pin | Joint | Original | Clone |
|---|---|---:|---|---|---|
| 17, 1 | GND | 38 | L18 | | |
| 31, 14, 15 | 3V3 to VSYS | 39 | L19 | | |
| 19 | NCE2 / GP26 | 31 | L11 | | |
| 20 | NWE / GP28 | 34 | L14 | | |
| 25 | NOE / GP27 | 32 | L12 | | |
| 2 | A14 | 19 | R2 | | |
| 3 | A12 | 16 | R5 | | |
| 4 | A7 | 10 | R11 | | |
| 5 | A6 | 9 | R12 | | |
| 6 | A5 | 7 | R14 | | |
| 7 | A4 | 6 | R15 | | |
| 8 | A3 | 5 | R16 | | |
| 9 | A2 | 4 | R17 | | |
| 10 | A1 | 2 | R19 | | |
| 11 | A0 | 1 | R20 | | |
| 12 | D0 | 20 | R1 | | |
| 13 | D1 | 21 | L1 | | |
| 16 | D2 | 22 | L2 | | |
| 21 | A13 | 17 | R4 | | |
| 22 | A8 | 11 | R10 | | |
| 23 | A9 | 12 | R9 | | |
| 24 | A11 | 15 | R6 | | |
| 26 | A10 | 14 | R7 | | |
| 27 | D7 | 29 | L9 | | |
| 28 | D6 | 27 | L7 | | |
| 29 | D5 | 26 | L6 | | |
| 30 | D4 | 25 | L5 | | |
| 32 | D3 | 24 | L4 | | |

Check adjacent solder joints for unexpected shorts. Contacts 14 and 15
share a supply by design. Contact 18 (CE1) has no corresponding Pico pad
in the r1 layout. Do not jumper it. The supply goes to VSYS, not pin 36.

Derived from the [r1 board file](../../pcb_src/CPAK2040_r1_PCB.json)
and [Pico pinout](https://datasheets.raspberrypi.com/pico/Pico-R3-A4-Pinout.pdf).
The clone is assumed to follow the same footprint.

## Bench results — 2026-12-30

| Check | Result | Evidence |
|---|---|---|
| Original Pico assembly, unpowered continuity | PASS | User reported all continuity checks passed |
| Clone assembly, unpowered continuity | PASS | User reported all continuity checks passed |
| Quake II with original Nintendo Controller Pak | PASS | Recognition and menu access observed by user |
| OEM save creation, reload and deletion | Unconfirmed | Menu observations only, no write test required on reference saves |
| Multiple controller ports | Unconfirmed | No clear multi-Pak indication observed. Port selection behavior unresolved |

Quake II reference behavior with the Nintendo Pak

- Normal boot warns against removing the Pak during reads.
- Options offers **Load Setup** and **Save Setup**. When no save exists,
  Save Setup prompts to create one and offers access to Pak management.
- Holding **Start** at boot opens the Pak manager directly. The observed
  choices were delete the selected entry or go back.

Use the same controller in port 1 with other accessories removed for the
first comparison. For a future bus-enabled build, check normal boot and
Start-held boot separately. Record any repair prompt and back out without
repairing or deleting. Compare a known disposable note and free pages
against Pack Manager when displayed. Multiple physical controllers are a
separate test from switching virtual packs on one board.

## Timing gate

Timing is BLOCKED pending
instrumentation. The original loop at 16c1cd8 uses GP0–14 for address,
GP15–22 for data and GP26–28 for control. Measure select, output enable,
write enable, address and data timing including bus release before enabling
an active replacement. Check the actual function of contact 19 on the bus.
The meter cannot establish timing. Do not flash a stock image over v0.2
data for this comparison.

The next diagnostic can sample GP26, GP27 and GP28 as inputs with internal
pulls disabled. Keep all data and address pins high impedance, avoid flash
writes, and report activity on GPIO25 after sampling. Compare idle, normal
boot and Start-held boot. A passive board cannot answer the controller, so
the game may stop probing early. Absence of observed writes is inconclusive.
This check cannot establish read response latency or data bus release.

## Phase 5A.1 — Record the passive monitor

Use the original Pico assembly first. This temporary image replaces the
standalone runtime. It cannot serve saves, navigate, or mount CPAK46USB.
All address, data and control pins are inputs with pulls disabled during
monitoring. Only GP25 drives the LED. No pack, metadata or log writes.

1. Before any firmware transfer, remove the assembly from the controller.
   In normal USB mode preserve and verify a current 45-pack backup for this
   board. Record its ID and selection. Stop on any mismatch or recovery
   warning. Eject and disconnect. Obtain explicit approval before flashing.
2. With only this assembly on USB, reconnect holding BOOTSEL. Check
   RPI-RP2 and INFO_UF2.TXT. Copy only
   `artifacts/CPAK2040-v02-phase5a1-passive.uf2`. Wait for automatic restart
   and LED activity before unplugging. Ignore counts with USB power and
   floating signals. Never connect USB while inserted in the controller.
3. With the N64 off, use Quake II, one controller in port 1, and the
   diagnostic assembly. Frame the LED and, if practical, the TV. Start video
   before power-on. Record at least 25 seconds at 30 or 60 fps. Leave any
   repair prompt alone. Do not press BOOTSEL. Power down.
4. Repeat from power off while holding Start on controller 1 through boot.
   Keep recording for at least 25 seconds. Report which clip is which,
   any on-screen prompt and the final repeating count. No game response
   from the Pak is expected. Power off before removal.
5. To return to normal operation use the same standalone ROM bootloader
   procedure with the board's verified v0.2 runtime (4.9.1 bundle uses
   `artifacts/CPAK2040-v02-45-phase4.6-div4-dev.uf2`). Never run provisioning.
   Recheck selection and compare all 45 packs with the pre-test backup.

### Reading the video

The first short blink marks startup. Each subsequent group starts four
seconds after the last group's start. Count pulses between long gaps.
Sampling continues during playback. Each group reflects cumulative
observations up to its start. Only a restart clears the observations.

| Blinks | Evidence observed |
|---|---|
| 1 | Running, no select transition or qualifying access observed |
| 2 | GP26 changed level without a qualifying access |
| 3 | Read pattern only |
| 4 | Write pattern only |
| 5 | Both patterns, in either order |

Pulses start 600 ms apart. After startup, 200 ms on means at least one
GP0–14 address line changed since boot. 400 ms on means none observed.
At 30 fps these are about 6 and 12 lit frames. A change may occur outside
a transaction. Floating inputs can produce false activity.

The classifier assumes active-low GP26 select. Read requires GP27 low and
GP28 high. Write requires GP28 low regardless of GP27. Each strobe must
first have been seen high. Two consecutive qualifying samples are required.
Polling can miss short pulses, especially during LED timing updates. These
patterns cannot prove a transaction completed or establish signal timing.

### Build and verification

Use the [Windows environment](../development.md) and SDK 1.5.1.

~~~powershell
cmake -S code -B .build/phase5a1 -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_BUS_PROBE=ON
cmake --build .build/phase5a1
python tests/run.py .build/phase5a1/CPAK2040-v02-phase5a1-passive.elf --batch
~~~

PASS on c4fa7a2 plus local changes. Host tests covered all control states,
stuck inputs, single-sample glitches, cumulative reports and timer wrap.
The build rejects combined probe and unified modes. Standalone runtime
and provisioning hashes remained unchanged. The probe retains 250 MHz
system clock and divider 4. ELF text 10,528 bytes, data 0, BSS 1,160.
Copy-to-RAM static estimate 11,688 bytes before stack and heap. UF2
programming range [0x10000000, 0x10002A00), reserved boundary 0x1008B000.
Disassembly shows output enable and LED updates use only bit 25. No
flash erase/program or multicore launch symbols were linked.

### Original Pico video results — 2026-12-30

**PASS** for passive activity detection on the original Pico, Quake II,
one controller. FFmpeg frame timestamps and green intensity were used to
count LED pulses in both user recordings. Times are seconds from clip start.

| Clip | Boot | Startup | First report | Last complete report starts | Result |
|---|---|---:|---:|---:|---|
| VID_20261230_152333 | Normal | 3.67 | 7.67 | 27.68 | Six groups of five short flashes |
| VID_20261230_153018 | Start held | 6.63 | 10.63 | 30.64 | Six groups of five short flashes |

Both clips show about 0.60 s between pulse starts within each group and
4.00 s between groups. Six to seven illuminated video frames at about 30 fps
fit the 200 ms address-activity indication. By the first report both read
and write patterns had been sampled with GP26 low and at least one address
line had changed. The flags latch, so later groups do not establish fresh
traffic. Code 5 does not independently establish a GP26 transition.

Clone probe NOT RUN. Bus timing remains BLOCKED pending instrumentation.
No data transfer, controller response or persistence was tested by these clips.

See the [Phase 5A.2 PIO and DMA study](phase-5a2.md) for passive capture
options and remaining measurement limits.
