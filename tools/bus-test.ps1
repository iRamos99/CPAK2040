param(
    [Parameter(Mandatory=$true)][ValidatePattern('^COM[0-9]+$')][string]$Port,
    [ValidateSet('ID','SLOW','MID','FAST','OBS','REPLAY','BOOTSEL','WIDTH','TURN','STRESS','CAL','READPAK','IDLELOW','BANKTEST')][string]$Action='ID',
    [string]$ExpectedId='50552078B0BD381C'
)
$ErrorActionPreference='Stop'
$serial=New-Object System.IO.Ports.SerialPort $Port,115200,None,8,one
$serial.DtrEnable=$true
$serial.ReadTimeout=if ($Action -eq 'IDLELOW') { 30000 } else { 8000 }
$serial.WriteTimeout=1000
try {
    $serial.Open()
    Start-Sleep -Milliseconds 200
    $serial.DiscardInBuffer()
    $serial.WriteLine('ID')
    $id=$serial.ReadLine().Trim()
    Write-Output $id
    $idleTesters = @("CPAK-MASTER-IDLE $ExpectedId","CPAK-MASTER-BANK $ExpectedId")
    if ($id -notin (@("CPAK-MASTER-1 $ExpectedId","CPAK-MASTER-2 $ExpectedId","CPAK-MASTER-3 $ExpectedId") + $idleTesters)) { throw "Unexpected device" }
    if ($Action -eq 'CAL' -and $id -notin (@("CPAK-MASTER-3 $ExpectedId") + $idleTesters)) { throw "Calibration requires 5B.4 or a newer tester" }
    if ($Action -in @('READPAK','IDLELOW') -and $id -notin $idleTesters) { throw "Read-only idle diagnostics require the idle or bank tester" }
    if ($Action -eq 'BANKTEST' -and $id -ne "CPAK-MASTER-BANK $ExpectedId") { throw "BANKTEST requires the two-bank fixture tester" }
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
