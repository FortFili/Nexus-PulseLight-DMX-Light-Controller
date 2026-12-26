param([string]$Python = '', [string]$Checkpoint = '')
$ErrorActionPreference='Stop'
if (!$Python) {
    $cmd=Get-Command python -ErrorAction SilentlyContinue
    if (!$cmd) { throw 'Installa Python 3.11 o indica il percorso con -Python.' }
    $Python=$cmd.Source
}
if (!(Test-Path -LiteralPath $Python -PathType Leaf)) { throw 'Python non trovato.' }
$venv=Join-Path $env:LOCALAPPDATA 'PulseLight\AnalysisEnv'
& $Python -m venv $venv
if ($LASTEXITCODE -ne 0) { throw 'Creazione ambiente Python fallita.' }
$exe=Join-Path $venv 'Scripts\python.exe'
& $exe -m pip install 'librosa==0.11.0'
if ($LASTEXITCODE -ne 0) { throw 'Installazione librosa fallita.' }
if ($Checkpoint) {
    $Checkpoint=(Resolve-Path -LiteralPath $Checkpoint).Path
    if (!(Test-Path -LiteralPath $Checkpoint -PathType Leaf)) { throw 'Checkpoint non trovato.' }
    & $exe -m pip install beat-this
    if ($LASTEXITCODE -ne 0) { throw 'Installazione Beat This fallita.' }
}
[Environment]::SetEnvironmentVariable('PULSELIGHT_PYTHON',$exe,'User')
$env:PULSELIGHT_PYTHON=$exe
if ($Checkpoint) { [Environment]::SetEnvironmentVariable('PULSELIGHT_BEAT_CHECKPOINT',$Checkpoint,'User'); $env:PULSELIGHT_BEAT_CHECKPOINT=$Checkpoint }
Write-Host 'Analizzatore configurato. Riavvia PulseLight (e PowerShell se necessario).' -ForegroundColor Green
