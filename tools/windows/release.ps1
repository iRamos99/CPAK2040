param([switch]$FirmwareOnly)
$ErrorActionPreference = 'Stop'
$epoch = $env:SOURCE_DATE_EPOCH
Push-Location (Join-Path $PSScriptRoot '..\..')
try {
    # Pin SDK build dates so setup resources can be checked against reviewed hashes.
    $env:SOURCE_DATE_EPOCH = '1798761600'
    foreach ($mode in 'PROVISION','RELEASE') {
        $dir = ".build/rc1-$mode"
        cmake --fresh -S code -B $dir -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON "-DCPAK_${mode}=ON"
        if ($LASTEXITCODE) { throw "Configure failed for $mode" }
        cmake --build $dir
        if ($LASTEXITCODE) { throw "Build failed for $mode" }
        $name = if ($mode -eq 'PROVISION') {'CPAK2040-v02-PROVISION-45'} else {'CPAK2040-1.0-rc1'}
        python code/check_image.py "$dir/$name.elf" "$dir/$name.uf2" 0x40000 --div4
        if ($LASTEXITCODE) { throw "Image validation failed for $mode" }
        Get-FileHash "$dir/$name.uf2" | Format-List
        arm-none-eabi-size "$dir/$name.elf"
        if ($LASTEXITCODE) { throw "Size report failed for $mode" }
    }
    python tests/run.py "$dir/$name.elf" --batch
    if ($LASTEXITCODE) { throw 'Firmware tests failed' }
    if (!$FirmwareOnly) {
        & "$PSScriptRoot/build.ps1" -Studio
        Copy-Item -LiteralPath LICENSE -Destination dist/LICENSE.txt
        Copy-Item -LiteralPath "$env:PICO_SDK_PATH/LICENSE.TXT" -Destination dist/Pico-SDK-LICENSE.txt
        Copy-Item -LiteralPath "$env:PICO_SDK_PATH/lib/tinyusb/LICENSE" -Destination dist/TinyUSB-LICENSE.txt
        Copy-Item -LiteralPath docs2/pack-manager.md -Destination dist/README.md
        Get-FileHash dist/CPAK2040-Pack-Manager-1.0-rc1.exe | ForEach-Object {
            "$($_.Hash)  CPAK2040-Pack-Manager-1.0-rc1.exe" | Set-Content -Encoding Ascii dist/SHA256SUMS
        }
    }
} finally {
    $env:SOURCE_DATE_EPOCH = $epoch
    Pop-Location
}
