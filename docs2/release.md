# Build and verify CPAK2040 Expanded v1.0.0-rc2

RC2 bundles Pack Manager, the expanded console and USB runtime, and a new-board provisioner. See the [Pack Manager guide](pack-manager.md) for setup and existing-board upgrades. Use the genuine original non-W Raspberry Pi Pico with RP2040 and 2 MiB of flash. Clone behavior varies. This candidate uses a 250 MHz system clock and 62.5 MHz nominal QSPI clock.

## Build from a clean checkout

Use Windows PowerShell, .NET Framework 4.8 with the 64-bit C# compiler and WPF, Python 3, Git, MinGW GCC, CMake 3.29.6, Ninja and Arm GNU 13.2.Rel1. Put the tools on PATH. Set `PICO_SDK_PATH` to an SDK 1.5.1 checkout with its pinned TinyUSB submodule.

~~~powershell
git clone --depth 1 --branch 1.5.1 https://github.com/raspberrypi/pico-sdk.git .build/sdk
git -C .build/sdk submodule update --init --depth 1 lib/tinyusb
$env:PICO_SDK_PATH = "$pwd\.build\sdk"
.\tools\windows\release.ps1
~~~

The script checks the boot divider and flash boundaries of both UF2s, builds Pack Manager, verifies its embedded resources, and runs the firmware and Windows test suites. The Windows suite generates HID frames that are replayed by the firmware suite. Use `-FirmwareOnly` for the firmware build and host tests that do not require Windows-generated frames.

The output in `dist/v1.0.0-rc2/` includes the Windows EXE, a runtime UF2 for verified upgrades, the user guide, software notices and SHA256SUMS. The provisioner is embedded for new-board setup. Keep the corresponding source and license notices available when distributing the binaries.

| Image | UF2 SHA-256 | Padded flash end |
| --- | --- | --- |
| Provisioner | `977912EC126745008A03668F74CE635A55455CD8F767CD269CC5E6F3E00DBFF4` | `0x10003400` |
| RC2 expanded runtime | `E6AEA355688203353E8C692DD50D23445CB95666E6011CCD970A5D2E2B9CE8D3` | `0x1000BE00` |

## Layout and release requirements

- Five folders each have eight contiguous configurable 32 KiB units and a fixed 32 KiB P09. A logical Pak can span one to three units in its own folder. Compact logical numbering skips combined units. Game bank-selection commands stay within the current Pak. BOOTSEL changes the active logical Pak.
- Both layout mirrors, the selection record, and the USB batch journal protect the mapping. A push reviews a fresh capture against a paired revision, verifies the physical units, and then publishes the new layout. P09 retains its own unit across layout edits.
- The console keeps the full logical Pak in SRAM. It waits five quiet seconds, verifies a journaled snapshot, then commits the selected Pak. Console and USB service use separate boots and share the SRAM allocation. An interrupted write with an unverifiable record can block access pending recovery.
- Firmware ends below flash offset `0x10000`. Console journal space covers `[0x10000,0x18000)`, `[0x52000,0x5b000)`, and `[0x81000,0x89000)`. USB staging, batch records, layout mirrors, and selection use `[0x8b000,0x98000)`. The 45 physical units occupy `[0x98000,0x200000)`. The board uses 2 MiB of flash. Offsets are relative to the flash base.
- Keep 128 KiB disabled. Use P09 for games that expect standard capacity. Quake II displayed a negative free-page count on an expanded test Pak, then saved to P09.

### Hardware acceptance before stable

The board-specific precursor passed layout push and history restore, console save and load across all three banks, live navigation, and Quake II settings on P09. The generic RC2 installer and exact bundled runtime remain candidates for physical acceptance.

1. On a fresh genuine Pico, run the bundled wizard. Verify the three uncached reads, initial 45 standard images, project pairing, format push, and selection persistence.
2. On a used board with a verified backup and clean journals, test the runtime-only upgrade. Verify the existing layout, selection and MPKs before writing again. Run USB cold starts, safe eject, mixed 64/96 KiB pushes and a history restore.
3. Test the exact RC2 runtime on the console. Cover cross-bank save, overwrite and cold load, live navigation, P09 and isolation. Compare the full flash capture after play.
4. On separate disposable hardware, exercise interrupted push and save recovery. Have an independently verified full backup before inducing interruption. Document the confirmed recovery and rollback procedure before a stable tag.
