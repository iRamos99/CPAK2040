param([switch]$V02, [switch]$SideBySide, [switch]$Studio, [switch]$UsbLayout, [switch]$Rc2)
if ($UsbLayout -and $Rc2) { throw 'Choose either the USB diagnostic or the RC2 package.' }
if ($UsbLayout -or $Rc2) { $Studio = $true }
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
    if ($Rc2) {
        $defines += @('/define:CPAK_RC2','/resource:.build\rc2-provision\CPAK2040-v02-PROVISION-45.uf2,provision.uf2',
            '/resource:.build\rc2-runtime\CPAK2040-Expanded-1.0.0-rc2.uf2,runtime.uf2')
    } else {
        $defines += @('/resource:.build\rc1-PROVISION\CPAK2040-v02-PROVISION-45.uf2,provision.uf2',
            '/resource:.build\rc1-RELEASE\CPAK2040-1.0-rc1.uf2,runtime.uf2')
    }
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
            $suffix = if ($Rc2) { '-1.0.0-rc2' } elseif ($UsbLayout) { '-phase6-usb-layout' } else { '-1.0-rc1' }
        }
        elseif ($SideBySide) { $suffix += '-phase4.4B-dev' }
    }
    $output = "artifacts\CPAK2040-Pack-Manager$suffix.exe"
    if ($Studio) { $output = ".build\CPAK2040-Pack-Manager$suffix.exe" }
    & $compiler @defines /nologo /warnaserror /target:winexe /optimize "/out:$output" tools\windows\PakFiles.cs tools\windows\PakManager.cs @offline
    if ($LASTEXITCODE) { throw 'Pack Manager compilation failed' }
    if ($Studio) {
        $app = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path $output).Path))
        $image = $app.GetType('SetupFirmware').GetMethod('Image', [Reflection.BindingFlags]'Static,NonPublic')
        foreach ($runtime in $false,$true) {
            $bytes = $image.Invoke($null, [object[]]@($runtime))
            Write-Output "PASS final executable setup resource runtime=$runtime bytes=$($bytes.Length)"
        }
        if ($UsbLayout -or $Rc2) { Get-FileHash $output | Format-List }
        else {
            New-Item -ItemType Directory -Force dist | Out-Null
            Copy-Item -LiteralPath $output -Destination dist
            Get-FileHash "dist\CPAK2040-Pack-Manager$suffix.exe" | Format-List
        }
    }
} finally {
    Pop-Location
}
