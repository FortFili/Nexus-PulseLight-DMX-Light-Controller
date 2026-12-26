# PulseLight + NEXUS 2.2.0 RC2 — FIX UI + abbinamento

Questa correzione parte dal FIX PARENT (crash UI WPF) e cambia solo i controlli grafici dell'editor rotazione e la pagina rete NEXUS.

## Correzione del primo screenshot
- L'editor rotazione NEXUS e DMX usa pulsanti a **due colonne**, non più quattro colonne strette e troncate.
- Angoli rapidi −15°, +15°, −90°, +90°; azzera, inserisci l'angolo e premi **Applica angolo** o Invio.
- Rotazione solo simbolo sul palco, mai pan/tilt DMX o relè.
- Le rotazioni vengono salvate con lo show come già in FIX PARENT.

## Abbinamento ESP32 — NON rigenerare chiavi
Il file `abbinamento.json` non è una configurazione scaricabile dal sito: è l'identità privata originale delle tue due schede ESP32. Il formato del progetto contiene `relay` e `audio`, ciascuno con `key`, `ap` e `ota`.
La nuova pagina Rete ha i pulsanti **Cerca sul PC** e **Scegli file JSON**. Cerca solo copie locali già esistenti, con accesso in sola lettura, e controlla che il formato sia valido prima di salvarne il percorso.

Percorsi comuni:
- `%APPDATA%\NexusLight\abbinamento.json` (vecchia app Windows)
- `%LOCALAPPDATA%\NexusLight\abbinamento.json` (eventuale installazione alternativa)
- `NEXUS-FIRMWARE\privato\abbinamento.json` (directory della compilazione delle schede)

In PowerShell puoi cercare i **percorsi**, senza mostrare le chiavi:

```powershell
$roots = @("$env:APPDATA\NexusLight", "$env:LOCALAPPDATA\NexusLight", "$HOME\Desktop", "$HOME\Documents", "$HOME\Downloads")
foreach ($root in $roots) {
  if (Test-Path -LiteralPath $root) {
    Get-ChildItem -LiteralPath $root -Filter 'abbinamento.json' -Recurse -File -ErrorAction SilentlyContinue |
      Select-Object -ExpandProperty FullName
  }
}
```

**Non inviare il contenuto del JSON, chiavi o password.** Se il file manca ovunque, il programma non può recuperare da solo i segreti degli ESP già configurati. Un eventuale nuovo abbinamento richiede una procedura deliberata con accesso fisico alle schede, mai una rigenerazione silenziosa durante la compilazione.

## Installazione
Esegui `COMPILA-E-INSTALLA-UNIFICATO.ps1` su Windows 11. Il build script continua a bloccare l'installazione se la compilazione .NET, i test o lo smoke-test WPF non riescono.

Regia musicale, DMX, canali CH1–6, CH7 fumo, CH8 extra e firmware non modificati.

Il controllo qui è statico e non sostituisce la compilazione e il collaudo grafico su Windows 11.
