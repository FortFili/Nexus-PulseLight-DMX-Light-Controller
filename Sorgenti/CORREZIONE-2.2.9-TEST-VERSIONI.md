# PulseLight + NEXUS 2.2.9 RC1 — correzione test delle versioni

## Motivo dell'interruzione

Nel registro della 2.2.9 la compilazione WPF, i test .NET e la pubblicazione erano riusciti. Il controllo Python `Analysis/test_nexus_227.py` interrompeva l'installazione in fase 4b con `AssertionError: compiled .NET package version`. Il test confrontava erroneamente il progetto con la stringa *fissa* `<Version>2.2.8-rc1</Version>`, mentre la versione corretta del progetto è `2.2.9-rc1`.

## Correzione applicata

- `Analysis/test_nexus_227.py`: il controllo legge adesso le proprietà reali dal file `.csproj` con un parser XML. Verifica una versione valida >= 2.2.7 e che `AssemblyVersion` e `FileVersion` siano coerenti con `Version` (incluso `PackageVersion` se esiste). Una versione futura coerente non richiede più di riscrivere il test della vecchia release.
- `COMPILA-E-INSTALLA-UNIFICATO.ps1`: descrizione del test aggiornata per rendere diagnostico un eventuale errore successivo.
- Nessuna modifica al codice WPF, all'analizzatore musicale, al controllo DMX, alla regia, al protocollo ESP o al firmware.

## Verifiche disponibili nell'ambiente di preparazione

- Riprodotto l'errore esatto con il test non corretto.
- Test originale corretto: 26/26 controlli superati.
- Contratti integrazione 2.2.8: 78/78 controlli superati.
- Test sorgenti servizio ESP, protocollo Wi-Fi, visibilita della rete, interfaccia WPF (controlli statici) superati.
- Test matematici gruppi A/B/C, sequenze e drop superati.
- Verificati 10 casi positivi e negativi di versionamento (versioni future coerenti accettate, mismatch/duplicati/versioni obsolete rifiutati).
- Integrità ZIP controllata e confronto dei file originali con quelli esportati.

**Non e stata eseguita una nuova compilazione Windows qui:** questo ambiente non dispone del runtime Windows WPF e del suo SDK .NET. Anche la prova con dispositivi fisici ESP/DMX e fumo resta da effettuare sull'impianto. Il registro del tuo PC, non questi test statici, e la conferma della compilazione WPF.

## Installazione

1. Estrai questo ZIP in una **nuova cartella**. Non avviare gli script dalla vecchia cartella 2.2.9 non corretta.
2. Esegui `AVVIA-INSTALLAZIONE.cmd` dalla cartella estratta.
3. Se appare un altro errore, condividi il nuovo `BUILD-UNIFICATO.log`.

**Non serve aggiornare il firmware ESP32** per questa modifica: riguarda unicamente il controllo del pacchetto software Windows.
