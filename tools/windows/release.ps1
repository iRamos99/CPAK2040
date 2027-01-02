param([switch]$FirmwareOnly)
$ErrorActionPreference = 'Stop'
$epoch = $env:SOURCE_DATE_EPOCH
Push-Location (Join-Path $PSScriptRoot '..\..')
try {
    # Pin SDK build dates so setup resources can be checked against reviewed hashes.
    $env:SOURCE_DATE_EPOCH = '1798848000'
    $provision = '.build/rc2-provision/CPAK2040-v02-PROVISION-45'
    $runtime = '.build/rc2-runtime/CPAK2040-Expanded-1.0.0-rc2'
    $images = @(
        @{ Path = $provision; Option = 'CPAK_PROVISION'; Limit = '0x40000' }
        @{ Path = $runtime; Option = 'CPAK_RELEASE_EXPANDED'; Limit = '0x10000' }
    )
    foreach ($image in $images) {
        $dir = Split-Path -Parent $image.Path
        $option = $image.Option
        $base = $image.Path
        cmake --fresh -S code -B $dir -G Ninja -DPICO_BOARD=pico -DCPAK_V02=ON "-D${option}=ON"
        if ($LASTEXITCODE) { throw "Configure failed for $option" }
        cmake --build $dir
        if ($LASTEXITCODE) { throw "Build failed for $option" }
        python code/check_image.py "$base.elf" "$base.uf2" $image.Limit --div4
        if ($LASTEXITCODE) { throw "Image validation failed for $option" }
        Get-FileHash "$base.uf2" | Format-List
        arm-none-eabi-size "$base.elf"
        if ($LASTEXITCODE) { throw "Size report failed for $option" }
    }
    $batch = @()
    if (!$FirmwareOnly) {
        # The Windows tests generate the frames replayed by the firmware suite.
        & "$PSScriptRoot/build.ps1" -Rc2
        $batch = @('--batch')
    }
    python tests/run.py "$runtime.elf" @batch
    if ($LASTEXITCODE) { throw 'Firmware tests failed' }
    if (!$FirmwareOnly) {
        $dist = 'dist/v1.0.0-rc2'
        $exe = 'CPAK2040-Pack-Manager-1.0.0-rc2.exe'
        $uf2 = Split-Path -Leaf "$runtime.uf2"
        New-Item -ItemType Directory -Force $dist | Out-Null
        Copy-Item -LiteralPath ".build/$exe","$runtime.uf2" -Destination $dist
        Copy-Item -LiteralPath LICENSE -Destination "$dist/LICENSE.txt"
        Copy-Item -LiteralPath "$env:PICO_SDK_PATH/LICENSE.TXT" -Destination "$dist/Pico-SDK-LICENSE.txt"
        Copy-Item -LiteralPath "$env:PICO_SDK_PATH/lib/tinyusb/LICENSE" -Destination "$dist/TinyUSB-LICENSE.txt"
        Copy-Item -LiteralPath docs2/pack-manager.md -Destination "$dist/README.md"
        Get-FileHash "$dist/$exe","$dist/$uf2" | ForEach-Object {
            "$($_.Hash)  $(Split-Path -Leaf $_.Path)"
        } | Set-Content -Encoding Ascii "$dist/SHA256SUMS"
    }
} finally {
    $env:SOURCE_DATE_EPOCH = $epoch
    Pop-Location
}
