# Phase 5A.2 — Passive PIO and DMA feasibility

The [implemented recorder and extraction procedure](phase-5a2-recorder.md)
supersede the study's proposed flash range and window sizes. The original
Pico's factory test record occupies part of the proposed second buffer.

Investigation on c4fa7a2 with the local Phase 5A.1 monitor, 2026-12-30.
This is a capture study. Keep the eventual SRAM service on the existing
GPIO interface. No PCB change, USB connection during play or new pack
storage allocation is required for the first experiment.

## What we can learn

The [5A.1 clips](phase-5a.md) show latched activity by the first report.
They give no timing within those first four seconds. A single PIO state
machine can sample the bus in parallel and DMA can retain consecutive
samples independently of CPU polling. See the Raspberry Pi
[logic analyser example](https://github.com/raspberrypi/pico-examples/tree/master/pio/logic_analyser)
and the [RP2040 datasheet](https://datasheets.raspberrypi.com/rp2040/rp2040-datasheet.pdf),
chapters 2 and 3.

Use GP0–14 for address, GP15–22 for data, GP26 for the candidate select
and GP27/28 for /OE and /WE. Leave these as SIO inputs with pulls disabled.
PIO can observe the input path without owning the output mux. Retain the
input synchronizers. Mask out GP23–25 and GP29–31 before comparing words.
No UART, console data output, BOOTSEL sampling or flash operations during
capture. Keep the LED off until acquisition ends.

## Compiled experiment

The local, ignored scratch project in `.build/phase5a2-study` uses SDK
1.5.1, Arm GNU 13.2.Rel1, copy-to-RAM, divider 4 and the existing 250 MHz
system clock. This clock exceeds the RP2040 rating. The test is compile
only. It has no report output and is unsuitable for installation.

~~~powershell
cmake -S .build/phase5a2-study -B .build/phase5a2-obj -G Ninja -DPICO_BOARD=pico
cmake --build .build/phase5a2-obj
arm-none-eabi-size .build/phase5a2-obj/study.elf
arm-none-eabi-nm -S .build/phase5a2-obj/study.elf
~~~

**PASS** compile and link, no compiler warnings. Text 10,988 bytes, data 0,
BSS 132,248 bytes. The 131,072-byte sample array is included in BSS.
Static estimate 143,236 of 270,336 bytes, leaving 127,100 before stack,
heap and alignment. No flash erase or program symbols. No UF2 generated.

The ten-instruction program forms 16,383 in X by shifting 14 ones into a
cleared ISR with left shift, then clears the ISR. Wait for the chosen strobe
high then low. Loop over IN PINS,32 and JMP X-- back to IN. End in a
self-jump so the FIFO cannot overflow after the requested final sample.
Use divider 1, autopush at 32 bits, joined RX FIFO, and start a 32-bit
PIO RX DREQ-paced DMA transfer to incrementing SRAM before enabling the SM.

| Quantity | Nominal per window |
|---|---:|
| Sample interval at two clocks per word | 8 ns |
| Sample rate | 125 MS/s |
| DMA payload rate | 500 MB/s |
| Samples | 16,384 |
| Buffer | 65,536 bytes |
| Duration | 131.072 µs |

These are calculated limits. **NOT RUN** on silicon. Reject a window on
RXSTALL, DMA error, timeout, short count or invalid completion state. Never
assume the DMA can sustain this rate. Verify first against a known internal
test pattern. If necessary try integer divider 2 for 16 ns sampling. Keep
interrupts and CPU traffic away from the sampling path.

The study arms /OE first and /WE second, each with a four-second timeout.
There is a blind interval during rearming. A write may precede the first
read, occur inside the first window, or never recur. Decode both strobe
types in every window. For a repeatable comparison use separate cold boots
with reversed trigger priority if a window is empty. Do not gate acquisition
on GP26 until its role is measured.

## Analysis and retrieval

Discard partial pulses at either boundary. The trigger has no prehistory,
so the first active pulse cannot establish setup time. Count complete
strobe edges, GP26 transitions, both-low overlap and address changes.
For each clean access measure low width, inter-access gap, address stability
before assertion and after release, and data stability on writes. Report
sample counts and nominal time with quantization and synchronizer uncertainty.
No observed address transition in a window gives only a lower bound.
Never treat undriven data during a read as an SRAM response.

1. **Recommended first run** — Reduce the trace in RAM. After capture,
   transmit a short repeating LED report for the existing phone camera.
   Include framing, trigger, validity, complete pulse counts, GP26 activity,
   minimum widths in ticks and a checksum. Reserve explicit values for
   missing and saturated fields. Validate the decoder against synthetic
   footage and reject corrupt frames. At 30 fps, 200 ms per bit gives about
   six frames per bit. A 96-bit report takes 19.2 seconds plus framing.
   Film at least two reports. Disconnecting power loses raw samples.
2. **Optional full trace** — Requires explicit approval for a diagnostic
   flash reservation and writes. One possible range is offsets
   [0x60000, 0x81000), comprising 128 KiB plus one metadata sector below
   scratch at 0x8B000. This is only a proposal. Verify ownership and a
   backup, enforce the lower linker limit, and reject occupied sectors.
   Write only after sampling stops, verify payload and commit metadata last
   with length and CRC. Prevent replay on restart. Retrieve with controller
   disconnected via ROM BOOTSEL and a tested read-only
   [picotool range save](https://github.com/raspberrypi/picotool).
   Local picotool availability and extraction remain unverified.

**BLOCKED** active bus timing sign-off. Passive capture can characterize
controller requests. It cannot show when a real Pak drives and releases data,
measure analog levels or prove a replacement avoids contention. The OEM Pak
occupies the same socket. An independent reference measurement is still
needed before enabling an active replacement.
