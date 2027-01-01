# Phase 5A.2 — One-shot passive recorder

Use only the original non-W Pico assembly with GP24 wired to VBUS sense.
The recorder is a temporary replacement for the 5A.1 monitor. It cannot
answer the controller or save games. Never connect USB while installed
in a controller. Keep USB disconnected throughout console testing.

## Bench procedure

1. Confirm the matching verified backup, ID and selection before obtaining
   installation approval. The 5A.1 monitor has no USB backup interface.
   Its pre-installation backup remains applicable if no other firmware or
   pack writes intervened. For the tested board the ID is E66540F0A3599F2B,
   selection F01P01 and pre-probe backup CRC 834B9040.
2. On USB alone, reconnect with BOOTSEL held. Confirm RPI-RP2, release,
   then copy only `CPAK2040-v02-phase5a2-trace.uf2`. Do not provision.
   After restart expect **CPAKTRACE**. Read **STATUS.TXT**. Continue only
   if empty. Eject in Windows and disconnect USB. Stop on mount failure,
   a format prompt or any unexpected status.
3. With the N64 off, insert the assembly in the only controller, port 1.
   Boot Quake II normally. Leave repair prompts alone. The LED starts dark
   during sampling. Allow at least 15 seconds. Solid means programming or
   verification may be active. Do not disconnect while solid. Wait for at
   least two matching groups below. Stop and report any unexpected pattern.
4. After the repeating result, turn off the console and remove the board.
   Connect USB normally without BOOTSEL. Inspect STATUS.TXT. When ready,
   extract the file as below. Eject before disconnecting.
5. **One stored capture per board.** Do not attempt a second Start-held
   capture after a successful write. Rebooting or reflashing the same UF2
   cannot clear the lock. Preserve the trace before considering a separately
   reviewed reset procedure. Never erase the whole flash.
6. To restore service use the previously verified runtime via BOOTSEL
   on USB alone (`CPAK2040-v02-45-phase4.6-div4-dev.uf2` for this board).
   Check selection and all 45 packs against the backup. The full-flash CRC
   will differ because of the stored trace.

| Repeating flashes | Meaning |
|---|---|
| 1 | Both windows completed and storage verified |
| 2 | One window valid and stored. Inspect the other window's flags |
| 3 | No usable acquisition. No storage attempted |
| 4 | Occupied region. No overwrite attempted |
| 5 | Internal counter test or storage verification failed. Stop and inspect |

## Extract

From the repository root, with Python 3 and the actual drive letter, run

~~~powershell
python tools/extract_trace.py D:\
~~~

Alternatively pass a local copy of TRACE.BIN. The extractor reads twice,
validates length, header, flags and both CRCs, and verifies a new local
copy in a unique directory under `.build/traces`. Use `--out` to change the
local parent. Keep traces private because sampled write data can include
game content. No drivers, picotool or Python packages are needed beyond
normal Windows mass storage support and Python itself.

- TRACE.BIN is the raw 123,136-byte capture. Its 256-byte little-endian
  header holds CPAKTR01, eight board ID bytes, clock, cycles, word count,
  two status fields, two CRC32 values, zero padding and a final header CRC.
- OE.csv and WE.csv contain nominal nanoseconds, address, sampled data pins
  and raw GP26, /OE and /WE levels. The corresponding VCD files open in a
  waveform viewer. Time zero is independent for each window.
- summary.json includes SHA-256, transitions and complete low pulse widths.
  Trigger pulses at a boundary are excluded from widths. Neither GP26
  qualification nor data validity is implied. Missing windows have error
  flags and no exported waveforms. Never interpret floating read data as a
  response. Partial captures can still contain both strobe types.

## Implementation and protection

The study's 64 KiB windows were reduced to 60 KiB each. A verified pre-probe
image had 256 occupied bytes at offset 0x7F000 (Pico Production Test).
Payload occupies [0x60000,0x7E000). The intervening 8 KiB remain untouched.
Only the first page of the erased 0x80000 sector receives metadata, last.
There is no erase operation. The recorder requires all destination bytes
erased, checks exact address and length, reads back the payload before
committing and checks both CRCs and board identity on load. Interrupted
writes can lock the recording area. Unverified content is never exposed.
The first recovery allocation remains at 0x8B000. GP24 high routes directly
to a separate read-only FAT12 volume with no MPK files or HID commands.

The internal PIO counter test checks 15,360 descending values through DMA
before sampling. GPIO synchronizers remain enabled. /OE then /WE each
trigger on high followed by low, with four seconds per attempt. Two clock
cycles per sample at 250 MHz give nominal 8 ns intervals and 122.88 µs
windows. No absolute time between them is recorded. FIFO stalls, timeout,
short DMA and DMA errors invalidate individual windows. At least one valid
window must show address and strobe variation. Sampling ends before any
programming. Core 1 stays parked. The LED is the only driven controller-side
indicator. No console bus lines are driven.

## Build and results

Use the [Windows development environment](../development.md).

~~~powershell
cmake -S code -B .build/phase5a2 -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_TRACE=ON
cmake --build .build/phase5a2
python tests/run.py .build/phase5a2/CPAK2040-v02-phase5a2-trace.elf --batch
~~~

**PASS** host tests on c4fa7a2 plus local changes, SDK 1.5.1, Arm GNU
13.2.Rel1. Tested wrong board, corrupt data, interrupted storage, occupied
destinations, guard regions, USB read bounds and write refusal, independent
FAT12 extraction, partial windows, VCD, CSV and synthetic pulse widths.
Normal runtime, provisioning and 5A.1 rebuilds retained identical hashes.
The recorder rejects simultaneous unified mode. ELF end 0x10006CD8 and
UF2 end 0x10006D00 below 0x10060000. Text 27,864 bytes, data 0, BSS
169,160. Static copy-to-RAM estimate 197,024 bytes before stack and heap.

## First physical capture — Quake II, original Pico, 2026-12-30

**PASS** PIO/DMA capture, on-device storage, USB enumeration and extraction
after power removal. One repeating blink reported. Both window flags zero.
Board E66540F0A3599F2B. The extractor read twice, checked header and payload
CRCs and verified the local copy. TRACE.BIN SHA-256
`92184b628ebd5241fdfcfaf56e1e58f18b7c8a221233fb4ccac57e8e9abbcbb8`.

Times below use nominal 8 ns ticks. Each 122.88 µs window starts inside
its triggering pulse, excluded from width and setup measurements.

| Window | GP26 | Complete low intervals (ns) | A0–14 during complete pulses | D0–7 |
|---|---|---|---|---|
| /OE | Low throughout | 9368–10344, 40904–41888, 72440–73424, 103984–104968 | 0x0021–0x0024 | 0x00, passive pins |
| /WE | High throughout | 33016–34000, 65544–66528, 98560–99544 | 0x0001–0x0003 | 0xFE |

The initial partial pulses were at 0x0020 and 0x0000 respectively.
Final address values settled 1968–1976 ns before complete /OE pulses.
Two address increments passed through intermediate values for one sample
each. The /WE window shows 1968 ns address setup and 984 ns data setup
for the three complete pulses. The sampled data remained 0xFE for another
1552 ns after each rising edge. This does not establish active drive time.

The 16c1cd8 control mask excludes GP26-high writes from standard SRAM.
No GP26 transition occurred within either window. Do not infer a bank
selection command or game save from 0xFE alone. The next capture should
qualify /WE with GP26 low and retain pre-trigger history. Preserve this
locked capture until a separate reset procedure has been reviewed.

**NOT RUN** post-test pack comparison. **BLOCKED** active timing sign-off
pending independent response and release measurements.
