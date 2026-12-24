# Phase 4.4A read-only maintenance

December 23, 2026. Development build based on 71a9f72 on phase-4-3.
Use a standalone original 2 MiB Pico disconnected from the controller.
The supported layout has 45 standard packs and mirrored generation 1 metadata.
Keep verified backups before installing firmware on a used device.

## Walkthrough

1. After startup, hold BOOTSEL for about two seconds three times, releasing
   for about half a second between holds. Wait two seconds after the last
   release. The threshold is 1,500 ms and the grouping window is 1,000 ms.
   One hold still enters backup and two enter selected-pack restore.
   Mixed sequences and four or more holds are ignored.
2. Confirm CPAK44READ with DEVICE.BIN and FLASH.BIN. Cancel any format prompt.
   Open artifacts/CPAK2040-Pack-Manager-v02-45-phase4.4A.1.exe and choose
   **Maintenance...** then **Capture / compare** with one maintenance Pico.
   The manager checks the volume, reads the report around the flash read,
   validates checksums and metadata, and saves a verified snapshot under
   %LOCALAPPDATA%\CPAK2040\Captures. Keep this private. It contains firmware,
   device information and all saves. Never copy FLASH.BIN to RPI-RP2.
3. **Backup as project** prompts for a parent folder and project name. After
   verification and pairing, the new local project opens automatically.
   Alternatively open an existing project and use **Pair / rename** to associate
   the board and alias. Pairing is local and separate from revision history.
   Clones are independent. The physical selection stays on the device.
4. **Verify project** takes a fresh capture and compares all 45 saved images.
   A full match establishes a common baseline. To bring changes into the
   project, use **Pull...** and review the local snapshot. Only device-only
   changes relative to a known baseline are preselected. Review conflicts and
   unknown history explicitly. Locked packs are protected. Stage the chosen
   copies, then use Undo or Save changes in the main window.
5. Eject through Windows after reads finish. No maintenance action writes to
   the Pico. Legacy selected-pack restore is separate and does not enforce a
   full flash capture. [4.4B](projects.md) requires separate review before
   adding deployment, including fresh backup, drift checks and confirmation.

## Wire format

USB serial is CPAK plus 16 hex digits from the SDK external flash ID plus
M for maintenance or P for normal pack volumes. Compare the ID portion.
The suffix separates Windows disk layouts. The ID does not authenticate a board.

FAT12 uses 4,106 sectors of 512 bytes with one reserved, four FAT and one
root sector. Each cluster spans four sectors. Volume serial is 0x4401.
Cluster 2 holds the 64-byte DEVICE.BIN. Clusters 3 through 1026 hold the
2,097,152-byte FLASH.BIN. Report integers are little-endian uint32.

| Byte offset | Field |
| --- | --- |
| 0 | Eight ASCII bytes CPAK44A1 |
| 8 | Eight raw SDK ID bytes |
| 16, 20 | Flash size and pack base 0x98000 |
| 24, 28 | Unit size 32768 and count 45 |
| 32, 36 | Layout generation and zero-based selection |
| 40, 44 | Flash CRC-32 and read-only capability 1 |
| 48-59 | Reserved zeros |
| 60 | CRC-32 over bytes 0-59 |

Both CRCs use CRC-32/ISO-HDLC.

## Build and evidence

From the configured [development environment](../development.md) run

~~~powershell
cmake --build .build/phase3-v02
cmake --build .build/phase3-legacy
python tests/run.py .build/phase3-v02/CPAK2040-v02-45-standalone-dev.elf
& ./tools/windows/build.ps1 -V02 -SideBySide
& ./tools/windows/build.ps1
~~~

- **PASS** both firmware builds, host gesture and volume tests, independent
  FAT walk, Windows offline tests including identity, comparison, locks and
  conflicts, legacy manager and seven local emulator bundles.
- **PASS** ELF flash footprint 37,524 bytes. The archived 75,264-byte
  artifacts/CPAK2040-v02-45-phase4.4A-dev.uf2 programs 0x10000000 through
  0x100092ff, below 0x10095000. Estimated SRAM including two 2 KiB stacks
  is 150,500 of 270,336 bytes. BOOTSEL sampler and flash erase/program
  routines mapped to SRAM. The sampler disassembly showed no calls.
- **PASS** one approved standalone update. Verified all 45 packs before
  flashing. Checked programmed pages against the post-update raw image,
  both layout copies, F05P09, read-only volume and repeated Windows captures.
  After a power cycle the backup serial had the same board ID and all 45
  files matched the original backup again. No provisioning or pack restore.
  The pre-update backup covers packs only. Raw captures are post-update.
- **NOT RUN** interactive maintenance dialog walkthrough, second physical
  board, identity across future firmware upgrades and N64 testing.
- **BLOCKED** physical batch deployment pending 4.4B protocol review.

## Pack Manager 4.4A.1

**Blank** means all bytes are FF. **Check** means the manager cannot read
the pack as a valid Controller Pak. Select it for details. A verified backup
preserves these bytes exactly. Keep the original before formatting, which
replaces the entire image. Save review shows the filename, pack transition
and readable notes. Hover for the full path and summary. Save all writes
the listed local files, including any pending external edits.

Operator PASS on 4.4A.1 for named project backup and automatic open,
formatting and adding three notes, verification, identifying differences
in Pull, pairing and renaming. See [4.4B preview](phase-4-4B.md).
