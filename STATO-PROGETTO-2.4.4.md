# PulseLight + NEXUS 2.4.4

Windows 11 x64 · 15 dicembre 2026 · aggiornamento della 2.4.3

## Cosa provare per primo

1. Apri **02 Regia musicale** con un brano preparato. Lascia Effetto PAR su Auto. Con **Solo composizione del brano** puoi ascoltare e vedere la scena preparata senza il disegno PAR aggiuntivo. Con **Gruppi e coppie** eviti i singoli automatici. Premi **Salva per questo brano e torna su Auto**. Prova il cambio brano e il ritorno al primo.
2. In **12 Regia · Audio digitale** usa Festival, ESP + DMX e l'uscita audio corretta. In 04B il profilo Equilibrato aggiornato usa il 95% della velocità, una dissolvenza colore di 80 ms e un passo ESP minimo di 150 ms. Una velocità più lenta impostata sulla singola scheda resta prioritaria. Solo le precedenti combinazioni predefinite esatte vengono migrate.
3. **Armo ESP** mostra due schede distinte. I comandi per entrambe sono in alto. I singoli Arma e Disarma agiscono sulla scheda indicata. I nomi delle uscite extra si trovano nella sezione espandibile in basso. Nella barra Sessione le autorizzazioni e i pulsanti live hanno righe distinte.
4. Controlla la pausa del player. Con Atmosfera abilitata i LED passano al fondo lento e tornano alla regia alla ripresa. Per le luci ESP fisse rimane disponibile il tasto TUTTE FISSE. L'ascolto digitale indipendente continua a seguire l'audio del PC.

## Perché alcuni effetti sembravano tutti uguali

La partitura calcolava già colori, intensità e movimenti in base al brano. In 2.4.3 il passaggio successivo riduceva al 15% l'intensità dei PAR fuori dal disegno. Su alcuni motivi rimaneva in primo piano un solo PAR. La coppia di colori aggiuntiva poteva anche coprire i colori originali della canzone.

Adesso il disegno si combina con la scena di partenza. In Auto le intro, i passaggi di respiro e alcune parti della strofa lasciano spazio alla composizione. Nei drop l'effetto tiene insieme più fari. Il brano guida la scelta tramite sezione, energia, carattere e disegno originale. Le scene scelte dall'operatore restano prioritarie. I 28 motivi manuali rimangono disponibili. Un motivo manuale fisso è globale e prevale sul programma automatico.

## Prova comparativa riproducibile

Stesso segnale simulato sulle due versioni. 32 secondi a 120 BPM con musica continua, colpi di 60 ms, 25 campioni al secondo e 800 campioni per stile. Il confronto include la regolazione temporale delle due schede. CUCINA indica le sei uscite luce, MOBILE il gruppo CH1. I campioni contano le richieste software dopo il filtro temporale. Non sono letture dei relè fisici.

| Stile | CUCINA tutta spenta, prima → ora | Luci CUCINA attive in media, prima → ora | MOBILE acceso, prima → ora |
| --- | ---: | ---: | ---: |
| Festival | 0 → 0 | 1,40 → 3,75 | 180 → 342 |
| Techno | 480 → 0 | 1,20 → 3,71 | 180 → 321 |
| Breakbeat | 480 → 0 | 0,80 → 2,49 | 125 → 342 |
| Trance | 0 → 0 | 2,10 → 2,81 | 180 → 342 |
| Melodico | 0 → 0 | 2,00 → 2,83 | 125 → 342 |

Festival è passato da 192 a 256 passi luminosi. Il silenzio è stato provato separatamente e azzera entrambe le richieste automatiche. Gli intervalli minimi sono controllati per ciascuna scheda. I passi non corrispondono alla frequenza fisica di un faro.

## Come distinguere le interruzioni

| Evidenza in Armo ESP | Interpretazione |
| --- | --- |
| Richiesta 00, lettura 00, scheda online e armata | Il programma ha chiesto lo spegnimento. Controllare la sorgente, le esclusioni, la scena e gli interventi manuali. |
| Richiesta attiva, lettura 00 per più aggiornamenti | La scheda non sta confermando quella luce. Annotare l'indicazione di armo e i contatori. |
| Aumento di verifiche rete, timeout o errori invio | La telemetria è in ritardo, la sessione è scaduta o il PC ha segnalato un errore UDP. |
| Aumento di disarmi remoti | Lo stato della scheda ha segnalato la perdita dell'armo senza una richiesta di disarmo dell'app. |
| Aumento di ritardi console o scadenze timeline | Il PC ha smesso di aggiornare il controllo o il riferimento del brano è scaduto. |

La trasmissione ripete meno spesso una maschera stabile già confermata. I cambi sono immediati e gli errori d'invio vengono contati. Il calcolo della posizione intermedia usa anche la velocità del player. Restano le protezioni sulla perdita di telemetria, senza riarmo automatico. Il firmware, il laser e i limiti di CH7 non sono stati modificati.

## Risultati e limiti

Compilazione Release win-x64 con runtime .NET 10 incluso. Superate le quattro suite .NET, incluse 681 verifiche generali, 86 di coreografia, la suite Studio e quella di integrazione. Quest'ultima comprende 560 combinazioni di motivo e posizione sui drop, salvataggio per canzone, separazione dei comandi manuali, UDP locale simulato, timecode a velocità diversa, ritardi e disarmo.

La prova fisica di USB-DMX, Wi-Fi, ESP, relè, fari e interfaccia Windows resta da eseguire sul posto. L'installer esegue all'avvio la verifica WPF senza uscite hardware, inclusa l'apertura della pagina di armo. Il risultato è registrato nei file UI-SMOKE.log e UI-SMOKE.trace.log.

## Sorgenti e continuità

- Regia PULSE in Core/SongDirection.cs, PulseSequence.cs e CoordinatedColors.cs. Salvataggio per identificativo in MusicDirector.cs. Pagina e riproduzione in PulseLight/AutoVisualDesk.cs e LivePlayback.cs.
- Regia digitale in Core/DigitalPhrasing.cs, LiveAudioFallback.cs e DirectorOutput.cs. Partitura ESP in NexusCuePlan.cs. Separazione delle schede in RelayOwnership.cs.
- Trasporto e controlli in PulseLight/NexusLink.cs, NexusIntegratedDesk.cs, NexusSettingsDesk.cs, NexusOperatorDesk.cs e SessionDesk.cs.
- Prove in NexusIntegrationTests/DigitalBench.cs e Release244.cs. Il test statico della 2.2.7 verifica anche il fattore di velocità del player. Il controllo della migrazione della 2.4.3 usa i nuovi valori del profilo.
- Ricompilare da Sorgenti con .NET 10 e NSIS 3.11. Lo script PowerShell verifica il digest della seconda console. Le note 2.4.3 sono conservate come storico. Il setup prova a copiare le configurazioni preesistenti in %LOCALAPPDATA%\PulseLight\prima-2.4.4 prima del primo utilizzo.
