#requires -Version 5.1
[CmdletBinding()]
param(
  [switch]$SoloCompila,
  [switch]$CompilaESP,
  [switch]$CaricaESP,
  [string]$FileAbbinamento = ''
)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$log=Join-Path $root 'BUILD-UNIFICATO.log'
Set-Location -LiteralPath $root
Start-Transcript -Path $log -Force | Out-Null
function CheckExit([string]$label){if($LASTEXITCODE -ne 0){throw "$label (codice $LASTEXITCODE). Registro: $log"}}
function Refresh-Path {
  $env:PATH=[Environment]::GetEnvironmentVariable('Path','Machine')+';'+[Environment]::GetEnvironmentVariable('Path','User')+';'+$env:PATH
}
function Install-WithWinget([string]$id){
  if(!(Get-Command winget.exe -ErrorAction SilentlyContinue)){throw "WinGet non disponibile: installa manualmente $id"}
  & winget.exe install --exact --id $id --accept-package-agreements --accept-source-agreements --disable-interactivity | Out-Host
  CheckExit "Installazione $id"; Refresh-Path
}
function Require-Command([string]$name,[string]$id){
  $c=Get-Command $name -ErrorAction SilentlyContinue
  if(!$c){Install-WithWinget $id;$c=Get-Command $name -ErrorAction SilentlyContinue}
  if(!$c){throw "Non trovo ${name}: chiudi PowerShell, riaprilo e ripeti lo stesso script"}
  return $c.Source
}
try {
  if(!$env:LOCALAPPDATA){throw 'Ambiente Windows richiesto'}
  if(![Environment]::Is64BitOperatingSystem){throw 'Windows x64 necessario'}
  if(Get-Process -Name PulseLight -ErrorAction SilentlyContinue){throw 'Chiudi PulseLight e NEXUS prima di compilare'}
  # NXL2 LINK FIX: abort if Windows is compiling an old regression test.
  $nxl2Test=Join-Path $root 'NexusIntegrationTests\NexusLinkRecovery.cs'
  if(!(Test-Path -LiteralPath $nxl2Test -PathType Leaf)){throw "FIX2 NXL2: file del test mancante: $nxl2Test"}
  $actualNxl2=(Get-FileHash -LiteralPath $nxl2Test -Algorithm SHA256).Hash.ToUpperInvariant()
  $expectedNxl2='71909685FC0C2DF0C901EB7B055A620F2840DD093F97B03D8E59F4134281A362'
  if($actualNxl2 -ne $expectedNxl2){
    throw "FIX2 NXL2: il file del test non corrisponde allo ZIP aggiornato. Estrai lo ZIP in una CARTELLA NUOVA, senza sovrapporla alle vecchie. SHA256: $actualNxl2"
  }
  Write-Host "[NXL2-LINK] Test corretto verificato. SHA256: $actualNxl2" -ForegroundColor Green
  # FIX2-CS0819: prevent building an old Console 2 source tree by mistake.
  $console2File=Join-Path $root 'PulseLight\SecondConsoleWindow.cs'
  if(!(Test-Path -LiteralPath $console2File -PathType Leaf)){throw 'FIX2-CS0819: SecondConsoleWindow.cs mancante'}
  $actualConsole2=(Get-FileHash -LiteralPath $console2File -Algorithm SHA256).Hash.ToUpperInvariant()
  $expectedConsole2='6CC5936AA127DF11DBF5D546598D523711FC93E9013A8771DC51C0064DAFAC96'
  if($actualConsole2 -ne $expectedConsole2){
    throw "FIX2-CS0819: sorgente Console 2 vecchio o modificato. Estrai in una cartella NUOVA. SHA256: $actualConsole2"
  }
  Write-Host "[FIX2-CS0819] Console 2 verificata. SHA256: $actualConsole2" -ForegroundColor Green
  Write-Host '[1/6] Controllo SDK .NET 10 e FFmpeg' -ForegroundColor Cyan
  $dotnet=Require-Command 'dotnet.exe' 'Microsoft.DotNet.SDK.10'
  $sdk=& $dotnet --list-sdks;CheckExit 'dotnet --list-sdks'
  if(!($sdk -match '^10\.')){
    Install-WithWinget 'Microsoft.DotNet.SDK.10'
    $dotnet=Require-Command 'dotnet.exe' 'Microsoft.DotNet.SDK.10'
    $sdk=& $dotnet --list-sdks;CheckExit 'dotnet --list-sdks'
    if(!($sdk -match '^10\.')){throw "Serve SDK .NET 10, sono presenti: $($sdk -join '; ')"}
  }
  $ffmpeg=Require-Command 'ffmpeg.exe' 'Gyan.FFmpeg'
  & $ffmpeg -version | Select-Object -First 1
  # Compile WPF before long-running test suites: fail fast on C# errors.
  Write-Host '[2/6] Compilazione WPF preliminare e test Core + NEXUS' -ForegroundColor Cyan
  & $dotnet build (Join-Path $root 'PulseLight\PulseLight.csproj') -c Release
  CheckExit 'Compilazione Windows/WPF'
  # Eliminate older compiled test assemblies before the regression suite.
  & $dotnet clean (Join-Path $root 'NexusIntegrationTests\NexusIntegrationTests.csproj') -c Release
  CheckExit 'Pulizia build di NexusIntegrationTests'
  foreach($project in @('NexusIntegrationTests\NexusIntegrationTests.csproj','Tests\Tests.csproj','ChoreoTests\ChoreoTests.csproj','StudioTests\StudioTests.csproj')){
    & $dotnet run --project (Join-Path $root $project) -c Release
    CheckExit "Test $project"
  }
  Write-Host '[3/6] Pubblicazione Windows con runtime incluso' -ForegroundColor Cyan
  $published=Join-Path $root 'BUILD\PulseLight-NEXUS'
  & $dotnet publish (Join-Path $root 'PulseLight\PulseLight.csproj') -c Release -r win-x64 --self-contained true -p:PublishTrimmed=false -o $published
  CheckExit 'Publish Windows x64'
  Write-Host '[3b/6] Smoke test grafico WPF senza connessione hardware' -ForegroundColor Cyan
  $smokeExe=Join-Path $published 'PulseLight.exe'
  $env:PULSELIGHT_UI_SMOKE='1'
  try {
    $smoke=Start-Process -FilePath $smokeExe -ArgumentList '--smoke-ui' -PassThru
    if(!$smoke.WaitForExit(45000)){
      Stop-Process -Id $smoke.Id -Force -ErrorAction SilentlyContinue
      throw 'Smoke test interfaccia scaduto dopo 45 secondi.'
    }
    if($smoke.ExitCode -ne 0){
      $report=Join-Path $published 'UI-SMOKE.log'
      $trace=Join-Path $published 'UI-SMOKE.trace.log'
      if(Test-Path $report){Write-Host '=== ECCEZIONE UI ===' -ForegroundColor Yellow; Get-Content $report | Out-Host}
      if(Test-Path $trace){Write-Host '=== FASI UI ===' -ForegroundColor Yellow; Get-Content $trace | Select-Object -Last 60 | Out-Host}
      throw "Smoke test WPF non superato (codice $($smoke.ExitCode)). Log: $report e $trace"
    }
    $result=Join-Path $published 'UI-SMOKE.log'
    if(!(Test-Path $result) -or (Get-Content $result -Raw).Trim() -ne 'OK'){
      throw 'Test UI non confermato dal programma.'
    }
  }finally{Remove-Item Env:PULSELIGHT_UI_SMOKE -ErrorAction SilentlyContinue}
  foreach($name in @('PulseLight.exe','PulseLight.dll','Analysis\analyze.py')){
    if(!(Test-Path -LiteralPath (Join-Path $published $name) -PathType Leaf)){throw "Publish incompleto: $name"}
  }
  Write-Host '[4/6] Analisi preventiva Python/librosa per le coreografie' -ForegroundColor Cyan
  $analysis=Join-Path $env:LOCALAPPDATA 'PulseLight\AnalysisEnv\Scripts\python.exe'
  if(!(Test-Path -LiteralPath $analysis)){
    $py=Require-Command 'py.exe' 'Python.Python.3.12'
    & $py -3.12 --version | Out-Host
    if($LASTEXITCODE -ne 0){
      Install-WithWinget 'Python.Python.3.12'
      $py=Require-Command 'py.exe' 'Python.Python.3.12'
      & $py -3.12 --version | Out-Host
      CheckExit 'Python 3.12'
    }
    & $py -3.12 -m venv (Join-Path $env:LOCALAPPDATA 'PulseLight\AnalysisEnv')
    CheckExit 'Creazione ambiente analisi'
  }
  & $analysis -m pip install 'librosa==0.11.0' | Out-Host
  CheckExit 'Dipendenze analisi musicale'
  Write-Host '[4b/6] Regressione matematica regia gruppi fisici A/B/C' -ForegroundColor Cyan
  & $analysis (Join-Path $root 'Analysis\test_stage_math.py')
  CheckExit 'Test StageComposition A/B/C'
  & $analysis (Join-Path $root 'Analysis\test_nexus_device_settings.py')
  CheckExit 'Contratto API originali NEXUS e impostazioni ESP32'
  & $analysis (Join-Path $root 'Analysis\test_nexus_227.py')
  CheckExit 'Contratto NEXUS: velocita, canali protetti e versioni .NET coerenti'
  & $analysis (Join-Path $root 'Analysis\test_nexus_228.py')
  CheckExit 'NEXUS 2.2.8 23 pattern, tasti, luci singole, clock unico e sicurezza'
  & $analysis (Join-Path $root 'Analysis\test_nexus_operator_230.py')
  CheckExit 'NEXUS 2.3.0 console in barra laterale, tasti, fumo, extra e regia rapida'
  & $analysis (Join-Path $root 'Analysis\test_nexus_digital_231.py')
  CheckExit 'NEXUS 2.3.1 ascolto WASAPI, doppia regia, tasti, protezioni e standby'
  & $analysis (Join-Path $root 'Analysis\test_music_source_232.py')
  CheckExit 'NEXUS 2.3.2 sorgente musicale unica, silenzio ESP e movimento DMX digitale'
  & $analysis (Join-Path $root 'Analysis\test_nexus_233.py')
  CheckExit 'NEXUS 2.3.3 regia digitale separata, armo e bilanciamento'
  & $analysis (Join-Path $root 'Analysis\test_nexus_234.py')
  CheckExit 'NEXUS 2.3.4 tasti multipli, console doppia e FX DMX'
  & $analysis (Join-Path $root 'Analysis\test_nexus_digital_styles_235.py')
  CheckExit 'Regia digitale: sei stili artistici, analisi percussioni, DMX/ESP e protezioni'
  & $analysis (Join-Path $root 'Analysis\test_nexus_236.py')
  CheckExit 'NEXUS 2.3.6: Console 2 operativa e regia digitale con profili aggiuntivi'
  & $analysis (Join-Path $root 'Analysis\test_nexus_237.py')
  CheckExit 'NEXUS 2.3.8: PCM/WASAPI, recupero, stato e test eseguibili'
  & $analysis (Join-Path $root 'Analysis\test_nexus_link_235.py')
  CheckExit 'NEXUS: heartbeat in verifica, fail-dark e diagnosi perdita armo'
  & $analysis (Join-Path $root 'Analysis\test_nexus_firmware_wifi_list.py')
  CheckExit 'Elenco reti ESP / protocollo firmware NXL2'
  [Environment]::SetEnvironmentVariable('PULSELIGHT_PYTHON',$analysis,'User')
  $env:PULSELIGHT_PYTHON=$analysis
  if($CompilaESP -or $CaricaESP){
    Write-Host '[5/6] Compilazione firmware NEXUS con chiavi ORIGINALI' -ForegroundColor Cyan
    $espRoot=Join-Path $root 'NEXUS-FIRMWARE'
    if(!(Test-Path $espRoot)){throw 'Sorgenti firmware non presenti nell archivio'}
    if(!$FileAbbinamento -or !(Test-Path -LiteralPath $FileAbbinamento -PathType Leaf)){
      throw 'Specifica -FileAbbinamento con il percorso del tuo abbinamento.json originale. Non si generano chiavi nuove automaticamente.'
    }
    $py=Require-Command 'py.exe' 'Python.Python.3.12'
    & $py -3.12 --version;CheckExit 'Python 3.12'
    $dev=Join-Path $espRoot '.venv\Scripts\python.exe'
    if(!(Test-Path $dev)){& $py -3.12 -m venv (Join-Path $espRoot '.venv');CheckExit 'Creazione venv'}
    & $dev -m pip install platformio==6.1.18;CheckExit 'PlatformIO'
    $private=Join-Path $espRoot 'privato'
    New-Item -ItemType Directory -Force -Path $private | Out-Null
    $target=Join-Path $private 'abbinamento.json'
    if(Test-Path $target){if((Get-FileHash $target).Hash -ne (Get-FileHash $FileAbbinamento).Hash){throw 'Chiavi private diverse: fermato per non danneggiare abbinamento'}}
    else{Copy-Item -LiteralPath $FileAbbinamento -Destination $target}
    $pio=Join-Path $espRoot '.venv\Scripts\pio.exe'
    Push-Location $espRoot
    try {
      foreach($role in @('esp_cucina','esp_mobile')){
        & $pio run -e $role;CheckExit "Firmware $role"
      }
      if($CaricaESP){
        Write-Warning 'Il caricamento modifica solo le schede collegate. Scollega i carichi dai relè prima del flash.'
        foreach($role in @('esp_cucina','esp_mobile')){
          $port=Read-Host "Porta COM di $role (INVIO per saltare)"
          if(!$port){continue}
          if($port -notmatch '^COM\d+$'){throw 'Porta COM non valida'}
          if((Read-Host "Scrivi SI per caricare $role su $port") -ne 'SI'){continue}
          & $pio run -e $role -t upload --upload-port $port;CheckExit "Upload $role"
        }
      }
    }finally{Pop-Location}
  }else{Write-Host '[5/6] Firmware NEXUS ORIGINALI conservati. Nessun caricamento USB.'}
  if(!$SoloCompila){
    Write-Host '[6/6] Installazione e collegamento desktop' -ForegroundColor Cyan
    $base=Join-Path $env:LOCALAPPDATA 'Programs\PulseLight-NEXUS'
    $stage=Join-Path $env:LOCALAPPDATA ('Programs\PulseLight-NEXUS-stage-'+[guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force -Path $stage | Out-Null
    Copy-Item -Path (Join-Path $published '*') -Destination $stage -Recurse -Force
    $backup=$null
    try {
      if(Test-Path $base){
        $backup=$base+'.bak-'+(Get-Date -Format yyyyMMddHHmmss)
        Move-Item -LiteralPath $base -Destination $backup
      }
      Move-Item -LiteralPath $stage -Destination $base
    }catch{
      if(!(Test-Path $base) -and $backup -and (Test-Path $backup)){
        Move-Item -LiteralPath $backup -Destination $base -ErrorAction SilentlyContinue
      }
      throw
    }
    $exe=Join-Path $base 'PulseLight.exe'
    foreach($location in @([Environment]::GetFolderPath('DesktopDirectory'),[Environment]::GetFolderPath('Programs'))){
      $shell=New-Object -ComObject WScript.Shell
      $shortcut=$shell.CreateShortcut((Join-Path $location 'PulseLight + NEXUS.lnk'))
      $shortcut.TargetPath=$exe;$shortcut.WorkingDirectory=$base;$shortcut.IconLocation="$exe,0"
      $shortcut.Description='PulseLight + NEXUS — console luci unificata';$shortcut.Save()
    }
  }else{Write-Host '[6/6] Solo compilazione: installazione omessa'}
  Write-Host "COMPLETATO: $published" -ForegroundColor Green
  Write-Host "Registro: $log"
}catch{
  Write-Host "ERRORE: $_" -ForegroundColor Red
  Write-Host "Leggi il registro: $log"
  throw
}finally{Stop-Transcript | Out-Null}
