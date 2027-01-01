# Phase 5A.3 · Quake II prompt recorder

Original non-W Pico only. GP24 senses USB power. Keep USB physically disconnected
whenever the board is in a controller. This diagnostic replaces normal firmware.
All controller pins remain inputs. The game may reject the accessory before
attempting any repair. No Controller Pak data is served, accepted or changed.

## Before the run

1. Verify the board ID, archived recording and pre-probe pack backup as in
   [5A.2](phase-5a2-recorder.md). Require explicit approval for flashing and
   separately for clearing the old recording. Never provision for this test.
2. The plain build has no erase function. For the occupied original board
   E66540F0A3599F2B use only the approved, archive-specific build ending in
   `-9F2B-rearm-92184b62.uf2`. Install through RPI-RP2 on USB alone.
   Release BOOTSEL before transfer. Installation alone leaves the trace locked.
3. On a matching USB boot, short flashes every half second offer reset for
   12 seconds before USB enumeration. Ignore to retain the trace. **Only after
   approval**, press early in that interval and hold until steady light turns
   off after five seconds. Release and wait through programming for six pulses.
   Reconnect normally on USB alone and confirm CPAKTRACE / STATUS.TXT says
   empty. Stop on any other result. Eject and disconnect.
4. Reset requires the archived header, hardware ID, both payload CRCs, valid
   header CRC and erased metadata tail. Only [0x60000,0x7E000) and
   [0x80000,0x81000) are erased. A power cut can leave a locked partial
   recording. Preserve it for inspection. No USB write command is exposed.

## Console run

1. With power off, insert the board in the only controller on port 1.
   Start Quake II normally. One very short flash every 1.5 seconds means
   waiting for Retry. Highlight Retry before arming.
2. Press and release BOOTSEL for about a quarter second. When steady light
   appears, immediately confirm Retry in the game. Allow up to 18 seconds.
3. Two very short flashes per group mean waiting for Repair. Highlight Repair,
   repeat the BOOTSEL press and choose Repair on steady light. If unavailable,
   arm anyway and wait without input. Record what actually happened.
4. Keep power on through the final steady programming light. Repeating
   200 ms pulses indicate results. One means both first windows captured,
   two means one, three means neither, four means occupied, five means
   self-test, acquisition or storage fault. Six is reserved for USB reset.
   Only the first two results produce a new recording. Wait for two complete
   result groups before powering off. Remove the board before USB.
5. On USB alone run `python tools/extract_trace.py D:/` using the actual
   CPAKTRACE letter. Keep TRACE.BIN and summary.json. Open viewer.html
   locally for zoom, pan and two-click delta measurements. CSV and VCD
   use separate time origins. The 5A.2 decoder path remains supported.

## Interpretation

CPAKTR02 keeps two 15,360-word slots. Each holds 4096 samples starting
around the first /OE or /WE falling edge, then 4096 from a separately
armed /WE fall with GP26 low, then zero padding. All-zero secondary means
timeout. Each window spans 32.768 us nominally with roughly 8 us of history.
Core 0 polls for edges while PIO and DMA stream. A two-sample check confirms
the edge near the expected position. A stalled FIFO or inconsistent trigger
rejects the run. No absolute timing across windows is available.

The first trigger waits up to 15 seconds. The second watches for three
seconds after rearming. Check WE_falls_GP26_low_ns in **both** windows.
Background traffic may trigger before the operator acts. Short pulses,
rearm gaps and missing controller responses can hide writes. Timeout
cannot prove no write occurred. Action names assume the order above.
A sampled data level alone cannot establish which side drove the bus.

## Build and validation

From the repository root with the existing Pico SDK and ARM toolchain set up,
use a fresh build directory. Omit TRACE_BACKUP for the plain build.

```powershell
cmake -S code -B .build/phase5a3 -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON -DCPAK_TRACE=ON -DCPAK_PROMPT=ON "-DTRACE_BACKUP:FILEPATH=$pwd/.build/traces/Trace-E66540F0A3599F2B-ce8_ix9x/TRACE.BIN"
cmake --build .build/phase5a3
python tests/run.py .build/phase5a3/CPAK2040-v02-phase5a3-prompt.elf --batch
```

Base and current commit c4fa7a2 with local diagnostics. PASS host tests,
CRC and board guard, circular wrap, simulated FAT12, decoder, ELF and UF2
bounds. PASS Chromium measurements on the archived 5A.2 recording.
Original 5A.2 text/BSS 27864/169160 bytes, rebuilt 27904/169160.
Plain 5A.3 text/BSS 28896/185544. Guarded 29680/185544 with BSS ending
at 0x20034C08 including alignment, below 0x20040000. DMA ring at 0x20008000.
Guarded UF2 ends at 0x10007400 exclusive, below 0x10060000.
NOT RUN hardware reset, long DMA streaming, prompt capture and post-test
pack verification. Active SRAM timing remains BLOCKED.
