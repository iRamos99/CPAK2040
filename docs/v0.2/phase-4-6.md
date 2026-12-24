# Phase 4.6 proposal for BOOTSEL and USB modes

Design only. The current firmware still uses one, two or three separate
long holds for backup, single restore and maintenance respectively.

## One hold, release to confirm

Measure total time from debounced press. Keep the 350 ms inter-click gap
independent of the maximum tap duration. At 350 ms of continuous pressure,
stop considering the press a tap. Do not restart the hold timer.

| Elapsed when released | Feedback while held | Proposed action |
| --- | --- | --- |
| Under 350 ms | Existing tap feedback after grouping | Existing 1 to 4 click navigation outside USB |
| 350 ms to under 2 s | None | Cancel |
| 2 s to under 4 s | One pulse at 2 s | Maintenance |
| 4 s to under 6 s | Two pulses at 4 s | Backup |
| 6 s to under 8 s | Three pulses at 6 s | Single restore |
| 8 s or longer | Rapid blink until release | Cancel, stay in current mode |

Only release commits. Freeze the indicated choice at the first release
edge and require a debounced release before acting. Reject mixed sequences.
Keep save and flash busy indications authoritative. Test release bounce,
boundary timing, timer wrap and short-click grouping on hardware.

## Switching without unplugging

The installed TinyUSB RP2040 driver implements tud_disconnect and tud_connect
by controlling the USB pull-up. Current enter_usb in code/main.c services
TinyUSB in a terminal loop. It does not poll BOOTSEL. Backup and restore
share a PID but have different geometry and access permissions. Maintenance
also changes the PID and adds HID. Windows must see a new enumeration.

First prototype a physical BOOTSEL selection after safe Windows eject.
Track explicit eject separately from volume failure or lost USB. Wait for
MSC completion, invalidate HID authorization and detach USB. Use a watchdog
restart with a validated one-shot mode request to clear cached USB state.
Consume it immediately, check layout and selection again and give recovery
priority. Never persist a writable mode across a power loss. Releasing
BOOTSEL before restarting also avoids holding it through reset.

Reject switching during live reads, an incomplete single restore, an armed
batch, flash programming or pending recovery. After normal completion preserve
the existing restore reset behavior. Test Windows eject signaling on both
simple and composite volumes before depending on it. If Windows does not
send a reliable eject command, keep the existing reconnect procedure.

Bench gates include all six directed transitions, cancellation, repeated
switches, fresh session and media identity, stale Windows cache, write
protection, Event 51, retained selection and identical pack bytes. A software
restart cannot substitute for a cold-start retention test. No host-triggered
entry into writable restore is proposed.
