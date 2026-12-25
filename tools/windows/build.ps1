param([switch]$V02, [switch]$SideBySide, [switch]$Studio)
if ($Studio) { $V02 = $true }
$ErrorActionPreference = 'Stop'
$defines = @()
$offline = @()
$suffix = ''
if ($V02) {
    $defines = @('/define:CPAK_V02')
    $suffix = '-v02-45'
    $offline = @('tools\windows\OfflinePack.cs','tools\windows\Workspace.cs','tools\windows\Desk.cs','tools\windows\Actions.cs','tools\windows\Transfers.cs','tools\windows\SaveSession.cs','tools\windows\Planning.cs','tools\windows\OfflineLayout.cs',
        'tools\windows\LocalPicker.cs','tools\windows\Journal.cs','tools\windows\Maintenance.cs','tools\windows\Unified.cs','tools\windows\PushPreview.cs','tools\windows\BatchSender.cs','tools\windows\MaintenanceWindow.cs','tools\windows\Session.cs','tools\windows\Project.cs','tools\windows\History.cs')
}
if ($Studio) {
    $defines += @('/resource:artifacts\CPAK2040-v02-PROVISION-45-div4.uf2,provision.uf2','/resource:artifacts\CPAK2040-v02-45-phase4.6-div4-dev.uf2,runtime.uf2')
    $offline += @('tools\windows\PicoGuide.cs','tools\windows\PicoSetup.cs','tools\windows\SetupFirmware.cs')
    $wpf = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\WPF'
    $defines += @('/define:CPAK_STUDIO',"/lib:$wpf",'/r:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,WindowsFormsIntegration.dll,System.Xaml.dll','/resource:tools\windows\Studio.xaml,Studio.xaml')
    $offline += @('tools\windows\Studio.cs','tools\windows\StudioViews.cs','tools\windows\DeviceView.cs','tools\windows\DialogUI.cs','tools\windows\SaveReview.cs','tools\windows\PlanningViews.cs')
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
        & $compiler @defines /nologo /warnaserror /optimize /out:.build\OfflineTests.exe tools\windows\PakFiles.cs /main:OfflineTests tests\OfflineTests.cs tests\ProjectTests.cs tests\MaintenanceTests.cs tests\Layout48Tests.cs tools\windows\PakManager.cs @offline
        if ($LASTEXITCODE) { throw 'Offline compilation failed' }
        & .\.build\OfflineTests.exe
        if ($LASTEXITCODE) { throw 'Offline tests failed' }
        if ($Studio) {
            & $compiler @defines /nologo /warnaserror /optimize /out:.build\StudioTests.exe /main:StudioSmoke tests\StudioTests.cs tools\windows\PakFiles.cs tools\windows\PakManager.cs @offline
            if ($LASTEXITCODE) { throw 'Workspace test compilation failed' }
            & .\.build\StudioTests.exe
            if ($LASTEXITCODE) { throw 'Workspace tests failed' }
            $suffix += '-phase4.9.1-dev'
        }
        elseif ($SideBySide) { $suffix += '-phase4.4B-dev' }
    }
    & $compiler @defines /nologo /warnaserror /target:winexe /optimize "/out:artifacts\CPAK2040-Pack-Manager$suffix.exe" tools\windows\PakFiles.cs tools\windows\PakManager.cs @offline
    if ($LASTEXITCODE) { throw 'Pack Manager compilation failed' }
} finally {
    Pop-Location
}
