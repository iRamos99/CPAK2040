param([switch]$V02, [switch]$SideBySide)
$ErrorActionPreference = 'Stop'
$defines = @()
$offline = @()
$suffix = ''
if ($V02) {
    $defines = @('/define:CPAK_V02')
    $suffix = '-v02-45'
    $offline = @('tools\windows\OfflinePack.cs','tools\windows\OfflineWindow.cs','tools\windows\Workspace.cs','tools\windows\Desk.cs','tools\windows\Actions.cs','tools\windows\Transfers.cs','tools\windows\SaveSession.cs','tools\windows\Planning.cs')
}
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
Push-Location (Join-Path $PSScriptRoot '..\..')
try {
    New-Item -ItemType Directory -Force .build, artifacts | Out-Null
    & $compiler @defines /nologo /warnaserror /optimize "/out:.build\PakFilesTests$suffix.exe" tools\windows\PakFiles.cs tests\PakFilesTests.cs
    if ($LASTEXITCODE) { throw 'Test compilation failed' }
    & ".\.build\PakFilesTests$suffix.exe"
    if ($LASTEXITCODE) { throw 'Pack file tests failed' }
    if ($V02) {
        & $compiler @defines /nologo /warnaserror /optimize /out:.build\OfflineTests.exe tools\windows\PakFiles.cs /main:OfflineTests tests\OfflineTests.cs tools\windows\PakManager.cs @offline
        if ($LASTEXITCODE) { throw 'Offline compilation failed' }
        & .\.build\OfflineTests.exe
        if ($LASTEXITCODE) { throw 'Offline tests failed' }
        if ($SideBySide) { $suffix += '-phase4.2' }
    }
    & $compiler @defines /nologo /warnaserror /target:winexe /optimize "/out:artifacts\CPAK2040-Pack-Manager$suffix.exe" tools\windows\PakFiles.cs tools\windows\PakManager.cs @offline
    if ($LASTEXITCODE) { throw 'Pack Manager compilation failed' }
} finally {
    Pop-Location
}
