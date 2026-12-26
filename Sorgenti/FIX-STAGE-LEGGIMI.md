# FIX-STAGE — correzione del test regia A/B/C (12 dicembre 2026)

**Base:** PULSE / NEXUS Studio 2.2.0 RC2. Questa distribuzione corregge il controllo `Analysis/test_stage_math.py` e rende la sua esecuzione obbligatoria nell'installer Windows. Non è una riscrittura della regia né una certificazione dell'impianto fisico.

## Diagnosi verificata

Il test storico si aspettava il testo `RigGroups.Phase(f)` in `Core/StageComposition.cs`. La logica di PulseLight 1.9 usa invece `RigGroups.Bank(f)` per selezionare **i tre gruppi fisici A/B/C**. `Phase(f)` è una mappa binaria distinta, utilizzata per le alternanze e alcuni routing strobo legacy. Cambiare il motore per superare la vecchia ricerca testuale avrebbe fatto perdere l'identità di C.

## Modifiche

1. `Analysis/test_stage_math.py`: conserva le 12.012 verifiche numeriche A/B, aggiunge 120.120 campioni A/B/C (inclusi gruppi fisici mancanti) e controlli sorgente su `RigGroups.Bank`, `RigGroups.Banks`, `BankLevel` e palette, senza accettare accidentalmente `Phase` nella partitura fisica.
2. `COMPILA-E-INSTALLA-UNIFICATO.ps1`: dopo aver predisposto Python/librosa, esegue il test aggiornato. In caso di errore il controllo blocca l'installazione.
3. Nessuna modifica ai file C# di regia, al protocollo DMX, alla traccia ESP32 o ai firmware.

**Comando rapido di verifica:** `python Analysis/test_stage_math.py` dalla root estratta. La compilazione completa richiede Windows e .NET 10 e si esegue con `COMPILA-E-INSTALLA-UNIFICATO.ps1`.

## Risultati realmente eseguiti qui

- PASS: `Analysis/test_stage_math.py` — 12.012 + 120.120 campioni e nove controlli sorgente.
- PASS: `Tests/verify_190_groups_ribbon.py` — 24.024 + 224.028 controlli numerici.
- PASS: `Analysis/test_analyze.py`, `Analysis/test_drops.py`, `Analysis/test_drive_math.py`, `Analysis/test_sequence_math.py`, `Analysis/test_theme_math.py`.
- Un'altra serie di test lunga non ha completato entro il timeout: **non dichiarata superata**.
- Non eseguiti: build WPF su Windows, smoke test grafico, output DMX e ESP32 reali.

**Attenzione ai manifest storici:** `Tests/PROTECTED-REGIA-R1-SHA256.txt` e `Tests/PROTECTED-R3-UNCHANGED-SOURCES.txt` rimangono volutamente **inalterati**, come fotografia delle versioni storiche. La RC2 aveva già nove differenze rispetto al vecchio elenco R1 di 37 file. La modifica esplicita del test storico aggiunge una differenza documentata. Il nuovo `SHA256-ATTUALE-FIX-STAGE.txt` è il riferimento di integrità per questo pacchetto, senza alterare i registri storici.
