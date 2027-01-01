# Build and verify 1.0 RC1

This package targets the original non-W Raspberry Pi Pico and Windows Pack Manager. The 1.0 name is the release track. The internal geometry remains v0.2, layout generation 1, and the USB protocol remains 4.6. The board runs at 250 MHz, above the RP2040 rated speed, with nominal 62.5 MHz flash. Hardware acceptance of the general-purpose runtime is pending.

## Build from the repository root

Use Windows PowerShell, .NET Framework 4.8 with the 64-bit Framework C# compiler and WPF, Python 3, Git, MinGW GCC, CMake 3.29.6, Ninja and Arm GNU 13.2.Rel1. Put the tools on PATH. Use Pico SDK 1.5.1 and its pinned TinyUSB submodule. For a fresh workspace with no SDK checkout:

```powershell
git clone --depth 1 --branch 1.5.1 https://github.com/raspberrypi/pico-sdk.git .build/sdk
git -C .build/sdk submodule update --init --depth 1 lib/tinyusb
```

For the existing local tool layout:

```powershell
$env:Path="$pwd\.build;$pwd\.build\cmake-3.29.6-windows-x86_64\bin;$pwd\.build\arm-gnu-toolchain-13.2.Rel1-mingw-w64-i686-arm-none-eabi\bin;C:\msys64\mingw64\bin;$env:Path"
$env:PICO_SDK_PATH="$pwd\.build\sdk"
.\tools\windows\release.ps1
```

The script runs fresh CMake configurations in dedicated build directories, checks ELF and UF2 ranges and the boot divider, runs `python tests/run.py <runtime.elf> --batch`, then calls `build.ps1 -Studio` for Windows tests and packaging. No hardware is required. Use `-FirmwareOnly` to skip the desktop step. Running the bare legacy CMake or desktop defaults produces older development targets.

The installer verifies exact SHA-256 pins in `tools/windows/SetupFirmware.cs`. The firmware stamps are fixed in CMake. If a build differs, investigate toolchain and binary differences before deliberately updating any pin. Preserve the bounds and negative tests. The executable's own digest can change on rebuild. Check that the build succeeded before using files from an earlier run.

## Package and evidence

`dist/` contains the Windows executable, guide, licenses and SHA256SUMS. The setup wizard embeds both UF2s. Keep development and provisioner images out of the public download. Preserve corresponding source and third-party notices for distribution. Neither the ignored `dist/` directory nor the private archive is part of a Git checkout.

| Image | Text | BSS | Padded UF2 end, exclusive | Embedded bytes |
| --- | ---: | ---: | --- | ---: |
| Provisioner | 13,224 | 3,464 | 0x10003400 | 26,624 |
| Standard runtime | 44,568 | 146,724 | 0x1000AF00 | 89,600 |

PASS on the working tree based at `c4fa7a2`. Both images have zero initialized data in the size report. RC1 runtime static estimate 191,292 of 270,336 bytes before stack and alignment overhead. Both fit below 0x10040000. ELF inspection found the call-free SRAM service at 0x200096B0, BOOTSEL at 0x20009868 and flash erase and program in RAM. PASS firmware host suite, simulated USB and interruption tests, Windows offline and workspace tests, wizard simulation and both final EXE resources. Local build log `.build/rc1-full.log`.

## Hardware gate before publication

**NOT RUN** for the RC1 combination. Unlike the serial-specific [5C.5C baseline](v0.2/phase-5c5c.md), the release target accepts different flash IDs except all-zero and all-FF. This does not detect the board model. Pairing, the standard layout checks and physical write confirmations still apply. Do not install the generic image on a diagnostic fixture.

1. Obtain explicit approval for each transfer. On a new original board follow the [wizard checklist](pack-manager.md). Verify 45 formatted Paks, save F01P02, restart and check the selection. Recheck the recovery copy and active board ID.
2. Exercise repeated USB cold starts, navigation, backup, one- and multi-Pak pushes, readback and safe eject. Stop on any checksum mismatch. Never run provisioning against used hardware.
3. With USB detached, validate console detection, save, overwrite, deletion, cold load, live switching, P09 and isolation. Compare all 45 images after play. Test power interruption only with separate approval and disposable hardware. Recovery is not proven atomic.
4. Record exact artifact hashes, board, results and any failures. Keep expanded layouts offline. Do not publish or tag a stable build until release review.

## Historical material

`artifacts/archive-pre-1.0/` holds previous local UF2s and desktop builds. Tests, recorder tools and legacy source targets remain for reproducing earlier behavior. Historical paths in phase reports refer to the former artifact locations. The [40-bank guide](development.md) and older reports are for regression research only.
