# CPAK2040

A battery-free Nintendo 64 Controller Pak built around the original non-W Raspberry Pi Pico, with a Windows app for organizing saves. Five folders hold nine independent 32 KiB Paks each. Use BOOTSEL to switch Paks and the LED to confirm the selection.

**1.0 RC1 is for testing.** The standard console firmware passed game tests on a board-specific development build. The new general-purpose runtime and bundled setup still need hardware acceptance. Extended layouts work offline only. Use disposable saves during validation.

**Disconnect the board from the controller before connecting USB. Never remove power while the save LED is solid.** A save waits for five quiet seconds before flash programming and verification.

## Start here

- [Pack Manager guide](docs2/pack-manager.md) covers setup, navigation, projects, note transfers, backup, push, recovery and eject.
- [Build and verify RC1](docs2/release.md) from source. The Windows build produces `dist/CPAK2040-Pack-Manager-1.0-rc1.exe` with both UF2s embedded. Generated binaries are ignored by Git.
- [Project handoff](docs2/handoff.md) summarizes test evidence, known limitations and the next experiments. [Technical specification](docs2/v0.2/README.md) and [roadmap](docs2/v0.2/roadmap.md) retain the internal v0.2 layout name.

For a new board choose **Device → Set up a new Pico**. For an existing installation, enter USB mode after startup with a two-second hold and choose **Manage device → Backup as project**. Preserve the backup before changing firmware. Older layouts have no automatic migration.

## Hardware

Use the original RP2040 Pico with 2 MiB flash and the CPAK2040 PCB. Order a 1.2 mm board with ENIG or hard gold contacts and a bevelled connector edge. See [Gerbers](gerber/), [PCB and schematic](pcb_src/) and [printable shell](stl/). Follow the PCB orientation labels. Avoid HASL on the edge connector. Clone results vary. Pico W and Pico 2 are unsupported.

## Credits and license

This fork by Izay Ramos builds on [zwenergy/CPAK2040](https://github.com/zwenergy/CPAK2040), including the original hardware, shell, SRAM emulation and USB work. The upstream baseline here is `16c1cd8`. See the [project license](LICENSE). Build and use at your own risk.

Firmware uses [Raspberry Pi Pico SDK](https://github.com/raspberrypi/pico-sdk) and [TinyUSB](https://github.com/hathach/tinyusb). The [Pico logic analyzer example](https://github.com/raspberrypi/pico-examples/tree/master/pio/logic_analyser) informed diagnostics. Pack format references include [Mupen64Plus](https://github.com/mupen64plus/mupen64plus-core), [libdragon](https://github.com/DragonMinded/libdragon) and [libreultra](https://github.com/n64decomp/libreultra). See [format research](docs2/v0.2/phase-4.md) and [expanded layouts](docs2/v0.2/phase-4-8.md).
