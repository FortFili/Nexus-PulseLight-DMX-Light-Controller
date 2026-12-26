# PulseLight + NEXUS 2.3.7 RC1 — FIX2 CS0819

## Errore risolto
In `PulseLight/SecondConsoleWindow.cs`, righe 36-37, due dichiarazioni del tipo `var a=..., b=...;` provocavano l'errore CS0819. Ogni variabile e' ora dichiarata singolarmente; nessuna funzionalita' e' stata modificata.

## Installazione
1. Estrai lo ZIP in una CARTELLA NUOVA sul Desktop, senza sovrapporla alle versioni precedenti.
2. Apri `PulseLight-NEXUS-2.3.7-FIX2-CS0819` ed esegui `AVVIA-INSTALLAZIONE.cmd`.
3. Verifica che il log inizi con il controllo NXL2 e con `[FIX2-CS0819] Console 2 verificata`.
4. La procedura compilera' Core e PulseLight, eseguira' le regressioni e pubblichera' Windows solo se tutti i controlli riescono.

## Limiti della verifica
Ho verificato i sorgenti modificati, l'integrita' dell'archivio e le dichiarazioni che causavano CS0819. In questo ambiente non e' installato l'SDK .NET 10: non posso attestare la riuscita della compilazione WPF o dei test C# su Windows prima del tuo collaudo.

## SHA256 sorgente Console 2
`B88AE9E1C0BFE6379DE50E1F48932E6320D59167A458F187A0D80EBEA01AB6FA`

Il firmware ESP32 e le protezioni di fumo, relè e laser non sono stati modificati.
