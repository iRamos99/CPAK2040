# CPAK2040 Expanded

CPAK2040 Expanded is a battery-free Nintendo 64 Controller Pak for the original Raspberry Pi Pico, with **CPAK2040 Pack Manager** for Windows. The board can serve 32, 64, and 96 KiB Paks. Each of five folders has eight configurable 32 KiB units and its own fixed 32 KiB compatibility Pak, P09.

**v1.0.0-rc2 is a release candidate.** The development firmware passed physical USB layout changes and 96 KiB console tests. The exact bundled RC2 setup and upgrade still need hardware acceptance. Use disposable saves for candidate testing.

## Get started

- [Use Pack Manager](docs2/pack-manager.md) for fresh setup, existing-board backup and upgrade, note transfers, layout edits, push verification, and recovery.
- [Build and verify RC2](docs2/release.md) for the pinned toolchain, bundled firmware and public release checks.

Open **Device → Set up a new Pico** for an empty board. On an existing board, enter USB mode with a two-second BOOTSEL hold after startup and use **Manage device → Backup as project** first.

**Remove the Pak from the controller before connecting USB. Wait for the solid save LED to go dark before removing power.**

## Hardware

Use a genuine, original non-W Raspberry Pi Pico (RP2040 with 2 MiB flash) and the CPAK2040 PCB. Tested clones behaved differently, including delayed live navigation and intermittent USB startup. Clone boards are outside the RC2 hardware support scope. Pico W and Pico 2 are unsupported. The candidate runs the RP2040 at 250 MHz.

See the [Gerbers](gerber/), [PCB and schematic](pcb_src/), and [printable shell](stl/). Use a 1.2 mm PCB with ENIG or hard gold edge contacts and a bevelled connector edge. Follow the PCB orientation labels.

## Credits and license

This fork by Izay Ramos builds on [zwenergy’s CPAK2040](https://github.com/zwenergy/CPAK2040), including the hardware, shell, SRAM emulation, and USB work. It includes firmware built with [Pico SDK](https://github.com/raspberrypi/pico-sdk) and [TinyUSB](https://github.com/hathach/tinyusb). Save-format references include [Mupen64Plus](https://github.com/mupen64plus/mupen64plus-core), [libdragon](https://github.com/DragonMinded/libdragon), and [libreultra](https://github.com/n64decomp/libreultra). See the [GPLv3 license](LICENSE).
