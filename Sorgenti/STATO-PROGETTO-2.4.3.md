# PulseLight + NEXUS 2.4.3

**Punto di ripresa del 15 dicembre 2026** · Windows 11 x64 · base 2.4.2.

Il pacchetto contiene l'installer e i sorgenti della stessa versione. Per proseguire una revisione, partire dalla cartella Sorgenti e dal test `NexusIntegrationTests/Release243.cs`. Le note sulle versioni più vecchie descrivono lo storico.

## Comportamento atteso

| Azione | Risultato |
| --- | --- |
| Tocco breve su STROBO DMX · impulso | Una richiesta per la durata configurata in 02. Il rilascio del tasto non la tronca. |
| STROBO DMX · mentre premuto | Rilascio, perdita del focus o limite di durata terminano il comando. |
| Ferma impulso | L'automatismo rimane armato. Un accento automatico può riprendere se previsto in quel momento. |
| STOP STROBO E DISARMA | Nessun nuovo strobo finché la sessione non viene riabilitata. |
| Tasto DMX senza ESP | Funziona anche con entrambe le schede scollegate. Il tasto combinato richiede entrambe le schede online e armate. |
| Spatial o Hybrid | Il manuale usa tutti i PAR abilitati e le teste confermate. Nel brano si usano almeno due PAR se disponibili, tutti sui drop con l'opzione attiva. Le selezioni esplicite restano circoscritte. |
| PULSE, impatto e burst del drop | Le teste confermate partecipano anche se la parte artistica aveva scelto un solo PAR. |
| Digitale | Gli attacchi ammessi con energia almeno 0,78 possono coinvolgere le teste confermate. Restano validi soglia, intervallo minimo e armo. |
| Pausa esplicita sul brano corrente | Atmosfera se abilitata. Dissolvenza e colore lento, senza strobo automatico. I precedenti effetti live restano sospesi. Un impulso manuale già attivo viene terminato all'ingresso. Un nuovo comando esplicito è possibile. |
| Ripresa | Raccordo verso la partitura o l'ascolto digitale automatico. La regia digitale indipendente resta separata dal player. |

Un collegamento USB-DMX nuovo parte in blackout. Le autorizzazioni della sola anteprima vengono annullate al collegamento. Il rapporto indica i byte consegnati al driver, senza misurare la risposta dei fari. Con la patch iniziale le teste sono agli indirizzi 61 e 81, con dimmer 64 e 84 e shutter 65 e 85. La corrispondenza va confermata sul profilo reale.

## Ritmo, colori e preferenze

- I 20 motivi precedenti conservano la numerazione. Si aggiungono Ventaglio dal centro, Iride dai bordi, Scia distanziata, Terna in corsa, Pendolo sfumato, Increspatura, Incrocio ed Eco a metà velocità.
- PULSE sceglie in funzione della sezione, del carattere e della forza del drop. Gli stili digitali con inseguimento cambiano disegno sul confine di quattro battiti. L'energia è mediata per evitare cambi di motivo tra due fotogrammi. La sola animazione di luce e colore può avanzare tra colpi mancanti. Lo strobo richiede un attacco rilevato. Con il silenzio l'uscita digitale automatica si azzera.
- In 04B il profilo Equilibrato usa dissolvenza cromatica di 100 ms, velocità 85%, contrasto 70%, palette ogni 4 battiti, passo minimo ESP 170 ms, soglia 65% e intervallo minimo digitale 2.000 ms. Il dimmer degli inseguimenti sale più rapidamente. Gli intervalli minimi dei singoli ESP rimangono prioritari.
- Si aggiorna una sola volta la combinazione esatta del vecchio Equilibrato con accenti bianchi spenti. Le personalizzazioni dei cursori e le vecchie associazioni sono conservate. Le nuove coppie cromatiche sono attive di base e disattivabili. Il verde resta disponibile, affiancato da un secondo colore. Le palette personalizzate hanno la precedenza.
- CH5 dedicato alle teste vale 0 di base e segue il comando originale. Un valore esplicito richiede una verifica del profilo e nuovo armo. Restano invariati i valori predefiniti CH5 normale e drop, il firmware, i limiti meccanici, i canali fumo ed extra e l'armo separato del laser.

## Mappa del codice

| Area | File principali |
| --- | --- |
| Tasti e stop | `Core/ShortcutMap.cs`, `PulseLight/PerformanceDesk.cs`, `NexusPerformanceKeys.cs`, `NexusIntegratedDesk.cs`, `SecondConsoleWindow.cs` |
| Shutter | `Core/StrobeRouting.cs` centralizza le destinazioni finali. `StrobeTrack.cs` costruisce gli eventi, `Lighting.cs` i byte. `PulseLight/StrobeDesk.cs`, `HardwareController.cs` e `DmxOutput.cs` gestiscono comando, uscita e diagnostica. |
| Regie | `Core/DigitalPhrasing.cs`, `DirectorOutput.cs`, `LiveAudioFallback.cs`, `PulseSequence.cs`, `PulseArrangement.cs`, `CoordinatedColors.cs`. I punti di ingresso sono `PulseLight/DigitalAudioDesk.cs` e `LivePlayback.cs`. |
| Pausa | `Core/PauseTransport.cs`, `PulseLight/PlayerConnection.cs` e `MusicDesk.cs`. La risposta del player e la posizione musicale hanno orologi distinti. Una posizione vecchia non rinnova il permesso di riprodurre la timeline. |
| Configurazione | `Core/MusicDirector.cs`, `PulseLight/DirectorControls.cs`, `DirectorMemory.cs`, `SessionDesk.cs`. La copia di aggiornamento è gestita in `Installer/Setup.nsi`. |

## Verifiche svolte

- Pubblicazione .NET 10 per win-x64 con runtime incluso. Le quattro suite Release sono passate. Tests ha superato 681 casi e ChoreoTests 86. StudioTests include il riconoscimento del carattere musicale. NexusIntegrationTests comprende il servizio Pulse Music simulato, la preparazione con FFmpeg e il passaggio fra due ESP simulati, pausa e cambio brano.
- La nuova suite 2.4.3 ha eseguito 3.448 verifiche, incluse ripetizioni per fotogramma. Il campione di 32 secondi a 120 BPM ha prodotto 192 passi, 10 motivi e 6 colori in Festival. I passi sono variazioni del disegno luminoso. I lampi fisici dipendono dal dispositivo e dal canale shutter.
- I due percorsi Spatial e Hybrid hanno prodotto complessivamente 72 fotogrammi con strobo attivo nei drop del campione. Verificati anche consenso negato, teste escluse, RGB di riserva quando il bianco è a zero, spegnimento, gruppi e rilascio.
- Superati i 25 script di verifica Python, inclusi controlli statici sui sorgenti, profili digitali, analisi PCM con librosa 0.11.0, scenari sintetici di drop e ripristino della cache. Gli script che verificano i collegamenti del codice sono aggiornati per la nuova disposizione delle funzioni.
- Il setup esegue su Windows una verifica WPF con destinazioni virtuali e nessuna porta aperta. Controlla la logica associata al tasto, senza simulare la tastiera fisica. Il test richiede Windows e non è stato eseguito nell'ambiente Linux di compilazione.

## Verifiche sull'impianto ancora necessarie

1. Prima di collegare i fari, verificare l'avvio, il comando a impulso e la tastiera nell'anteprima. In caso di errore dell'installer conservare i due file UI-SMOKE nella cartella del programma.
2. Verificare che il profilo reale e la modalità DMX delle teste coincidano con la patch. Confrontare i comandi e l’ultimo TX nel rapporto. Se il valore arriva ma il faro non risponde, annotare modello, modalità e tabella canali prima di modificare la calibrazione.
3. Provare pausa, ripresa, brano successivo e fallback con la versione del player effettivamente installata. Controllare anche il dispositivo WASAPI e la copertura Wi-Fi. Le prove simulate non certificano la latenza, la risposta ottica, i limiti fisici o la tenuta dell’impianto.

## Per ricompilare

Usare .NET 10 con il supporto per destinazione Windows e NSIS 3.11. Il file `Installer/Files.nsh` elenca i componenti per la disinstallazione. Se si cambiano le dipendenze, confrontarlo con la pubblicazione. Lo script PowerShell di compilazione controlla l'hash di `PulseLight/SecondConsoleWindow.cs` e va mantenuto allineato al sorgente verificato. Il percorso normale per installare questa versione è l'eseguibile incluso nello ZIP.
