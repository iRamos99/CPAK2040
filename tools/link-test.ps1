param(
    [Parameter(Mandatory=$true)][ValidatePattern('^COM[0-9]+$')][string]$Port,
    [ValidateSet('ID','SCAN','BOOTSEL')][string]$Action='ID'
)
$ErrorActionPreference='Stop'
$serial=New-Object System.IO.Ports.SerialPort $Port,115200,None,8,one
$serial.DtrEnable=$true
$serial.ReadTimeout=3000
$serial.WriteTimeout=1000
try {
    $serial.Open()
    Start-Sleep -Milliseconds 200
    $serial.DiscardInBuffer()
    $serial.WriteLine('ID')
    $id=$serial.ReadLine().Trim()
    if ($id -notmatch '^CPAK-LINK-1 [0-9A-F]{16}$') { throw "Unexpected ID $id" }
    Write-Output $id
    if ($Action -ne 'ID') {
        $serial.WriteLine($Action)
        if ($Action -eq 'SCAN') {
            $result=$serial.ReadLine().Trim()
            if ($result -ne 'PASS 26 lines') { throw "Scan did not pass. $result" }
            Write-Output $result
        }
    }
} finally {
    $serial.Dispose()
}
