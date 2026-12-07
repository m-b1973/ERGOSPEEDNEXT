# Cattura il traffico USB mentre il vecchio ErgoSpeed avvia l'acquisizione.
# Da eseguire in una PowerShell aperta come amministratore, dopo il riavvio che segue l'installazione di USBPcap.
# I file .pcap finiscono in ErgoSpeedNext\probe-log (non salvati in git).
# Durante la cattura non digitare nulla: viene registrato anche il traffico di tastiera e mouse.

$ErrorActionPreference = 'Stop'
$exe = 'C:\Program Files\USBPcap\USBPcapCMD.exe'
$uscita = Join-Path $PSScriptRoot '..\probe-log'
$secondi = 60

New-Item -ItemType Directory -Force $uscita | Out-Null
$processi = foreach ($i in 1..6) {
    $file = Join-Path $uscita "usb$i.pcap"
    Start-Process $exe -ArgumentList "-d \\.\USBPcap$i -o `"$file`" -A" -PassThru -WindowStyle Hidden
}

Write-Host ""
Write-Host "Cattura avviata per $secondi secondi. Adesso:" -ForegroundColor Green
Write-Host "  1. apri il vecchio ErgoSpeed (ergospeed_2023.exe)"
Write-Host "  2. premi AVVIA"
Write-Host "  3. muovi un po' il filo"
Write-Host "  4. premi di nuovo il pulsante per fermare l'acquisizione"
Write-Host "  5. chiudi ErgoSpeed e aspetta la fine del conto alla rovescia"
Write-Host ""

for ($s = $secondi; $s -gt 0; $s--) {
    Write-Progress -Activity 'Cattura USB in corso' -Status "$s secondi rimanenti" -PercentComplete (100 * ($secondi - $s) / $secondi)
    Start-Sleep -Seconds 1
}
$processi | Where-Object { -not $_.HasExited } | Stop-Process -Force
Write-Progress -Activity 'Cattura USB in corso' -Completed

Get-ChildItem $uscita -Filter 'usb*.pcap' | Where-Object Length -gt 0 |
    Format-Table Name, @{ n = 'KB'; e = { [math]::Round($_.Length / 1KB) } }
Write-Host "Fatto. Torna a Claude e scrivi che la cattura è finita." -ForegroundColor Green
