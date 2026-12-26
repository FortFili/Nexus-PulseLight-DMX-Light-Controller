# PulseLight + NEXUS 2.3.7 — FIX CS0266 Breakbeat

Base: 2.3.7 RC1 AUDIT WASAPI REGIA, nessun altro sorgente dell'applicazione alterato.

## Errore correggibile
`Core/LiveAudioFallback.cs`, istruzione `kitchen` nel ramo `Breakbeat`:
la cascata di operatori condizionali viene valutata con tipo `int`, mentre
la maschera delle uscite ESP cucina ha tipo `byte`.
La conversione esplicita `(byte)(...)` e' stata applicata all'intera espressione.
Ogni maschera usa solo i bit CH1-CH6, quindi e' nell'intervallo 0..63.

## Verifiche svolte
- ZIP leggibile e controllo CRC OK.
- Sostituzione puntuale di un solo blocco in un solo sorgente C#.
- Controllo statico di parentesi e della maschera protetta CH7/CH8.
- Analisi di equivalenza per ogni combinazione del nuovo effetto Breakbeat.
- Esecuzione del test Python di integrazione 2.3.7.

## Da verificare su Windows
Compilazione .NET 10/WPF, suite NexusIntegrationTests e funzionamento reale
regia/ESP/DMX. Questo pacchetto non dichiara superate tali prove.

## Installazione
Estrarre in una cartella nuova. Eseguire `AVVIA-INSTALLAZIONE.cmd` dalla
cartella `PulseLight-NEXUS-2.3.7-FIX-CS0266`.
Non e' necessario aggiornare il firmware ESP32.
