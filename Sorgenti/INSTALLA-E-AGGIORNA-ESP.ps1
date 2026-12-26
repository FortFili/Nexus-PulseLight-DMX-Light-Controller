#requires -Version 5.1
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
Write-Host '[1/2] Compilo, collaudo e installo PULSE / NEXUS WPF' -ForegroundColor Cyan
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'COMPILA-E-INSTALLA-UNIFICATO.ps1')
if($LASTEXITCODE -ne 0){throw 'Build/installazione WPF non superata: i firmware NON sono stati caricati.'}
Write-Host '[2/2] Compilo i firmware ESP con il file abbinamento originale. Upload USB SOLO con conferma.' -ForegroundColor Cyan
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'AGGIORNA-SOLO-ESP.ps1')
if($LASTEXITCODE -ne 0){throw 'Firmware ESP non compilato/caricato: consulta l errore PlatformIO sopra.'}
Write-Host 'Procedura completata. Verifica le reti memorizzate nella pagina NEXUS / Wi-Fi.' -ForegroundColor Green
