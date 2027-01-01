# CPAK2040 handoff · 2027-01-01

Start with this report, [release checks](release.md) and the [Phase 6 gate](v0.2/roadmap.md#6-expanded-packs-and-protected-layout-editing). Follow the repository's AGENTS.md. Consult individual phase reports when reproducing a result. Earlier 10- and 40-Pak instructions are historical.

## Current state

Use `code/board45.c` for RC1 startup. The historical 40-Pak entry
point lives in `code/legacy40.c` and is excluded from the release build.

Branch `pack-manager`. Upstream zwenergy baseline `16c1cd8`, fork baseline for v0.2 `36d2fcc`, last committed project snapshot at handoff `c4fa7a2` (Phase 4.9). Phase 5 and RC1 include **uncommitted and untracked source**. Preserve the working tree, including new C files, headers, tools, tests and reports. A checkout of that commit alone cannot reproduce RC1. Review `git status --short` before staging. Keep captures, saves, debug logs, local binaries and toolchains out of source control.

The original non-W RP2040 Pico emulates one 32 KiB N64 Controller Pak at a time. Five folders each contain eight configurable storage units plus a permanently separate P09. Four taps select P09. The device is authoritative after gameplay. Pack Manager edits local copies, records revisions, compares a fresh recovery capture and writes only after review. [User guide](pack-manager.md).

## Evidence and limits

| Area | Result |
| --- | --- |
| Phases 1–3 | PASS geometry, navigation, selection retention and 45-image standalone USB checks. |
| Phase 4 | PASS project editing, note transfers, history, unified USB, push and verify, safe eject, setup and offline layouts in their respective versions. Device layouts remain standard. |
| Phase 5A–B | Passive captures and two-Pico tests informed bus timing. The fixture's earlier 768 ns turnaround test stopped before writing. Reversed roles remain untested. See [calibration](v0.2/phase-5b4.md). |
| Original E66540F0A3599F2B | PASS [5C.5C handoff](v0.2/phase-5c5c.md), Quake II switching and persistence. F03P05 held six disjoint notes using 65 pages from Quake II, Turok Dinosaur Hunter, Extreme-G, Gauntlet Legends, THPS2 and Wipeout 64. [Game evidence](v0.2/roadmap.md#5c6-multi-game-compatibility-on-5c5c). |
| Clone 50552078C0C8879C | Experimental. [5C.7E](v0.2/phase-5c7.md) passed cold loads, live switching and isolation. USB failed on boot six with one cable and passed 10/10 with another. Cause unresolved. Its 650 ms delay and divider 8 are clone experiments. |
| RC1 | PASS host builds, simulations and embedded resource checks. NOT RUN on hardware. The 250 MHz CPU is overclocked. Use an original Pico and disposable saves. |
| Phase 6 | NOT RUN. 64 and 96 KiB editing exists on PC. Physical expanded layouts, deployment and game switching remain disabled. |

## Where to work

- `code/board45.c` starts the standard runtime. USB uses `navigation.c`, `volume.c`, `batch.c` and `batch_usb.c`. The public USB protocol is still 4.6. `code/main.c` also holds shared BOOTSEL and USB helpers.
- `sram_bench.c` contains the live core 1 bus loop. Keep code and dependencies in SRAM. `live45.c` coordinates staging and switching. A quiet bus can hold all three controls low. Preserve both qualified idle paths and reject a switch if writes race it. Never use an unconditional timeout.
- `console45.c` checks mirrored standard layout, persisted selection and destination. Console saves wait five quiet seconds, publish a verified recovery copy and then update the real Pak. Whole-device power-loss safety remains unproven. See [journal limits](v0.2/phase-5c4.md). Preserve all reservations in the [flash map](v0.2/README.md).
- `tools/windows/` contains the WPF workspace, project and USB logic. `OfflineLayout.cs`, `Planning.cs` and [4.8](v0.2/phase-4-8.md) explain offline ownership and safe splits. Keep device controls blocked for expanded projects.
- Verified local reference dumps include `.build/5c6-games-7781bcc6.bin` and `.build/5c7e-console-72632155.bin`. Never assume a prior dump describes a currently connected board. Verify a fresh backup before a used-device flash. Obtain explicit transfer approval. Never power from USB in a controller.

## Next session

1. Review and checkpoint the complete source tree. Validate RC1 on a new original Pico using the [acceptance checklist](release.md). Preserve established test boards as controls. An erased selection can display F01P01 on USB while the console refuses startup. Establish a persistent selection before the controller test.
2. Begin Phase 6 with a host-only 64 KiB model in one folder. Keep the game's internal bank selector independent of BOOTSEL selection. Verify both banks, cross-bank note chains, directory and allocation checks, invalid indices, P09 isolation and five-folder boundaries. Never concatenate two ordinary filesystems.
3. Budget SRAM using the actual map, stacks, staging and journal. RC1 static use is already 191,292 of 270,336 bytes. Review multi-unit interrupted-write recovery, layout generation and USB snapshot semantics before enabling device writes. Obtain approval for changed storage or USB semantics.
4. Prove the emulator with the fixture and disposable saves before console testing. Record game-specific detection, format, free pages, spanning writes, cold loads and fallback to P09. Test 96 KiB only after 64 KiB passes. Keep 128 KiB disabled pending a separate review. Finish Pack Manager release polish after the protocol stabilizes.
