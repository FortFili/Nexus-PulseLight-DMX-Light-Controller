# PulseLight + NEXUS 2.3.4 RC1 — Fix CS0136

Questa correzione risolve l'errore di compilazione del progetto di test `NexusIntegrationTests` alla riga 105 di `Program.cs`.

## Correzione
La variabile locale `fx` del ciclo che verifica i nuovi preset DMX (BassKick, PrismShift, SideCut e HeadWeave) era in conflitto con un'altra variabile `fx` dichiarata successivamente nello stesso programma (piano NEXUS `fast-pattern`). Il compilatore C# produceva l'errore CS0136.

Il ciclo dei quattro nuovi preset usa ora `presetUnderTest`; sono stati aggiornati anche i due riferimenti interni. I test e il comportamento dell'app non sono stati semplificati o disabilitati.

## Installazione
1. Estrai questo ZIP in una CARTELLA NUOVA sul Desktop. La cartella è `PulseLight-NEXUS-2.3.4-FIX-CS0136` (non la precedente `...-RC1`).
2. Avvia `AVVIA-INSTALLAZIONE.cmd` dalla nuova cartella.
3. Lo script ricompila e ripete l'intera suite di test; passa alla pubblicazione Windows soltanto se tutto riesce.

## Verifiche svolte qui
- Integrità ZIP e checksum degli altri file confrontati con la versione 2.3.4 originale.
- Esatta sostituzione dei tre riferimenti nella sezione di test; `var fx` successivo conservato.
- Test FIX2-NXL2 del pacchetto preservato senza modifiche e hash verificato.
- Non è stato possibile compilare .NET 10/WPF in questo ambiente Linux. La build completa e la prova fisica devono essere eseguite su Windows.

Nessuna modifica a Core, app WPF, firmware ESP32, DMX o regia. Non occorre aggiornare gli ESP.
