#requires -Version 5.1
[CmdletBinding()]
param(
  [string]$FileAbbinamento = '',
  [string]$CucinaPort = '',
  [string]$MobilePort = ''
)
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot 'NEXUS-FIRMWARE'
if(!(Test-Path -LiteralPath (Join-Path $root 'platformio.ini'))){throw 'NEXUS-FIRMWARE non trovato.'}
if(!$FileAbbinamento){
  Add-Type -AssemblyName System.Windows.Forms
  $dialog = New-Object System.Windows.Forms.OpenFileDialog
  $dialog.Title = 'Seleziona il tuo abbinamento.json ORIGINALE (non crearne uno nuovo)'
  $dialog.Filter = 'Abbinamento NEXUS (abbinamento.json)|abbinamento.json|File JSON|*.json'
  if($dialog.ShowDialog() -ne [System.Windows.Forms.DialogResult]::OK){throw 'Abbinamento originale necessario per compilare firmware compatibili.'}
  $FileAbbinamento = $dialog.FileName
}
if(!(Test-Path -LiteralPath $FileAbbinamento -PathType Leaf)){throw 'File abbinamento inesistente.'}
try {
  $pair = Get-Content -LiteralPath $FileAbbinamento -Raw -Encoding UTF8 | ConvertFrom-Json
  foreach($role in @('relay','audio')) {
    $dev = $pair.$role
    if(!$dev -or $dev.key -notmatch '^[0-9a-fA-F]{64}$' -or
       $dev.ap.Length -lt 8 -or $dev.ota.Length -lt 12) {throw 'Abbinamento originale non valido.'}
  }
} catch {throw 'Impossibile leggere il file di abbinamento originale. Nessuna chiave generata.'}
$private = Join-Path $root 'privato'
New-Item -ItemType Directory -Force -Path $private | Out-Null
$local = Join-Path $private 'abbinamento.json'
if(Test-Path $local){
  if((Get-FileHash $local -Algorithm SHA256).Hash -ne (Get-FileHash $FileAbbinamento -Algorithm SHA256).Hash){
    throw 'La copia privata contiene un abbinamento DIVERSO. Compilazione bloccata per proteggere le chiavi ESP.'
  }
}else {Copy-Item -LiteralPath $FileAbbinamento -Destination $local}
$py = Get-Command 'py.exe' -ErrorAction SilentlyContinue
if(!$py){throw 'Python 3.12 non trovato. Installa Python 3.12 prima di procedere.'}
& $py.Source -3.12 --version
if($LASTEXITCODE -ne 0){throw 'Python 3.12 non disponibile.'}
$venv = Join-Path $root '.venv'
$python = Join-Path $venv 'Scripts\python.exe'
if(!(Test-Path -LiteralPath $python)){
  & $py.Source -3.12 -m venv $venv
  if($LASTEXITCODE -ne 0){throw 'Creazione ambiente Python fallita.'}
}
& $python -m pip install 'platformio==6.1.18'
if($LASTEXITCODE -ne 0){throw 'Installazione PlatformIO fallita.'}
$pio = Join-Path $venv 'Scripts\pio.exe'
Push-Location $root
try {
  Write-Host 'Compilazione firmware ESP-CUCINA e ESP-MOBILE con le chiavi ORIGINALI' -ForegroundColor Cyan
  foreach($role in @('esp_cucina','esp_mobile')){
    & $pio run -e $role
    if($LASTEXITCODE -ne 0){throw "Compilazione $role fallita; nessuna scheda caricata."}
  }
  $build = Join-Path $root '.pio\build'
  Write-Host 'I due firmware sono compilati:' -ForegroundColor Green
  Write-Host (Join-Path $build 'esp_cucina\firmware.bin')
  Write-Host (Join-Path $build 'esp_mobile\firmware.bin')
  foreach($item in @(@('esp_cucina',$CucinaPort),@('esp_mobile',$MobilePort))){
    $role = $item[0];$port = $item[1]
    if(!$port){$port=Read-Host "Porta COM di $role (INVIO per NON caricare)"}
    if(!$port){continue}
    if($port -notmatch '^COM[0-9]+$'){throw "Porta COM non valida: $port"}
    Write-Warning "Collega soltanto $role tramite USB, scollega i carichi dai relè e verifica la porta $port. NON cancellare la flash."
    if((Read-Host "Scrivi SI per caricare $role su $port") -cne 'SI'){Write-Host "Caricamento $role saltato";continue}
    & $pio run -e $role --target upload --upload-port $port
    if($LASTEXITCODE -ne 0){throw "Caricamento $role fallito. Controlla porta e log PlatformIO."}
    Write-Host "$role aggiornato; verifica ONLINE e reti salvate nell'app" -ForegroundColor Green
  }
}finally{Pop-Location}
Write-Host 'Terminato. Nessuna cancellazione flash; abbinamento originale riutilizzato.' -ForegroundColor Green
