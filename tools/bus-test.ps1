param(
    [Parameter(Mandatory=$true)][ValidatePattern('^COM[0-9]+$')][string]$Port,
    [ValidateSet('ID','SLOW','MID','FAST','OBS','REPLAY','BOOTSEL','WIDTH','TURN','STRESS','CAL')][string]$Action='ID',
    [string]$ExpectedId='50552078B0BD381C'
)
$ErrorActionPreference='Stop'
$serial=New-Object System.IO.Ports.SerialPort $Port,115200,None,8,one
$serial.DtrEnable=$true
$serial.ReadTimeout=8000
$serial.WriteTimeout=1000
try {
    $serial.Open()
    Start-Sleep -Milliseconds 200
    $serial.DiscardInBuffer()
    $serial.WriteLine('ID')
    $id=$serial.ReadLine().Trim()
    Write-Output $id
    if ($id -notin @("CPAK-MASTER-1 $ExpectedId","CPAK-MASTER-2 $ExpectedId","CPAK-MASTER-3 $ExpectedId")) { throw "Unexpected device" }
    if ($Action -eq 'CAL' -and $id -ne "CPAK-MASTER-3 $ExpectedId") { throw "Calibration requires 5B.4" }
    if ($Action -ne 'ID') {
        $cmd=$Action.ToUpperInvariant()
        $serial.WriteLine($cmd)
        if ($cmd -ne 'BOOTSEL') {
            do {
                $line=$serial.ReadLine().Trim()
                Write-Output $line
            } until ($line.StartsWith('DONE ') -or $line -eq 'ERROR')
            if ($line -ne "DONE $cmd PASS") { throw "Test failed" }
        }
    }
} finally {
    $serial.Dispose()
}
