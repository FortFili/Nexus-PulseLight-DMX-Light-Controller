# PulseLight + NEXUS 2.3.1 RC1 - Correzione CS1501

## Causa
Nel file `Core/LiveAudioFallback.cs`, righe originali 34-37, quattro chiamate a
`Math.Max` usavano **tre argomenti**. L'API `System.Math.Max` in .NET 10
accetta solo **due argomenti** per ciascuna invocazione.

## Intervento
Ogni espressione `Math.Max(a, b, limite)` e stata sostituita da
`Math.Max(Math.Max(a, b), limite)`, conservando gli stessi tre valori e
lo stesso massimo finale.

Aggiunto un controllo statico di regressione in
`Analysis/test_nexus_digital_231.py`, gia richiamato dalla procedura di
installazione. Non sono state modificate funzionalita, firmware o configurazioni.

## Installazione
1. Estrarre questo ZIP in una nuova cartella.
2. Aprire `PulseLight-NEXUS-2.3.1`.
3. Avviare `AVVIA-INSTALLAZIONE.cmd`.

## Verifica
I test Python verificano l'assenza di `Math.Max` e `Math.Min` con tre
argomenti nel motore digitale e i contratti dell'integrazione.
La compilazione .NET 10 e la prova WASAPI sul PC Windows sono ancora necessarie.
