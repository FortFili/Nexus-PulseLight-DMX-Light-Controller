PULSELIGHT + NEXUS 2.4.4  |  Windows 11 x64

PRIMO AVVIO
Chiudi PulseLight, estrai lo ZIP e avvia PulseLight_NEXUS_2.4.4_Setup_x64.exe.
Usa il nuovo collegamento PulseLight + NEXUS 2.4.4. La versione precedente
ha una cartella separata e condivide i dati. Il firmware ESP resta invariato.
Il programma di installazione controlla l'interfaccia e prova comandi DMX
in memoria. I file UI-SMOKE.log e UI-SMOKE.trace.log riportano il risultato.

Il setup tenta di conservare show.json e director-settings.json esistenti in
%LOCALAPPDATA%\PulseLight\prima-2.4.4 senza sostituire le prime copie.
Verificale prima di tornare a una versione precedente. Le scelte per brano
richiedono la 2.4.4.

NOVITÀ DELLA 2.4.4

02  REGIA MUSICALE
Seleziona Auto in Effetto PAR. Una scelta fissa vale per entrambe le regie.
Con il brano pronto, scegli la direzione e premi Salva per questo brano
e torna su Auto. La scelta resta associata all'identificativo Pulse Music.
- Auto conserva la composizione originale in intro, pause e parti della
  strofa. La arricchisce con coppie, gruppi e accenti nei punti energici.
- Solo composizione del brano lascia la scena preparata senza inseguimenti
  PAR aggiunti. La traccia strobo conserva i suoi controlli separati.
- Gruppi e coppie esclude gli accenti automatici su un solo PAR.
- Contrasto alto rende più evidenti le figure in movimento.
Le scene esplicite restano prioritarie. I motivi singoli si possono ancora
scegliere manualmente. Salva per questo brano riporta il selettore su Auto.

12  REGIA · AUDIO DIGITALE
Scegli l'uscita audio e la modalità ESP + DMX. Per iniziare prova Festival
con Equilibrato. In 04B il nuovo Equilibrato ha velocità 95%, dissolvenza
80 ms e passo minimo ESP di 150 ms. Gli intervalli impostati per ciascuna
scheda restano prioritari. I profili personalizzati sono conservati.
Con musica continua i cinque stili più energici tengono attivi gruppi
di luci sui cassoni e fanno rispondere MOBILE. Il silenzio spegne le luci
automatiche. Minimal, Atmosfera e NEXUS classico restano più specifici.

ARMO ESP E INTERRUZIONI
Apri Armo ESP in alto. Ogni scheda ha Arma, Disarma e i suoi contatori.
In alto trovi Arma entrambe e BLACKOUT + DISARMA NEXUS. In Sessione i
controlli DMX sono separati dai pulsanti di esecuzione. Il blackout
generale resta sempre in alto. Non viene eseguito alcun riarmo automatico.

Se CUCINA si spegne, leggi la relativa scheda in Armo ESP.
- Richiesta 00 significa che il programma sta chiedendo luci spente.
  Controlla sorgente, silenzio, scena, partecipazione e modalità manuale.
  Se serve, rilascia gli interventi manuali per restituire gli ESP alla regia.
- Una richiesta diversa da 00 con lettura 00 può essere temporanea. Se
  persiste, controlla il profilo dei relè e le conferme della scheda.
- Verifiche rete e timeout contano i ritardi della telemetria. Disarmi
  remoti conta una perdita di armo segnalata dalla scheda. Ritardi console
  e scadenze timeline identificano rispettivamente arresti degli aggiornamenti
  del PC e riferimenti musicali scaduti. Sono indizi distinti.
- Se il problema si ripete, annota i contatori e il punto del brano. Le
  maschere sono esadecimali e comprendono soltanto le luci musicali.
- Un comando su MOBILE non sospende più la regia di CUCINA e viceversa.

PROVA LO STROBO
1. Parti dall'anteprima, con l'uscita USB-DMX scollegata. Apri Impostazioni,
   Musica, Regia e timing, 02 · Strobo e routing. Seleziona Pulse · show
   completo e Spatial oppure Hybrid. Controlla livello e master.
2. In Sessione abilita Strobo. Premi STROBO DMX · impulso per una prova.
   Ferma impulso interrompe il manuale e mantiene l'armo automatico.
   STOP STROBO E DISARMA toglie anche l'automatico. ESC resta il blackout.
3. Per la tastiera apri 09 Tasti · DMX + ESP. Scegli un tasto libero e
   NEXUS · STROBO DMX · impulso. Salva con Sostituisci tutto. La variante
   mentre premuto termina al rilascio o alla durata massima. Per un tocco
   breve usa impulso. I campi di testo trattengono i tasti di scrittura.
   Le associazioni precedenti restano invariate. Un vecchio tasto legato
   a una selezione fissa conserva quella selezione.
4. Le azioni per PAR e teste sono separate. L'effetto DMX + ESP richiede
   anche l'uscita DMX attiva ed entrambe le schede online e armate.
   Lo strobo DMX da solo lascia liberi i relè.
5. Le teste partecipano solo con profilo verificato. Controlla sul manuale
   che la modalità effettiva usi 13 canali e CH5 come shutter. Non abilitare
   la conferma in caso di dubbio. In 04B il CH5 dedicato a 0 segue i PAR,
   un valore diverso applica alle sole teste il comando verificato. Il valore
   DMX non esprime Hz. Il programma non rileva da solo il modello reale.
6. Per l'uscita reale collega USB-DMX e scegli Attiva uscita DMX. L'armo
   dell'anteprima non passa alla porta fisica. Conferma la sessione soltanto
   dopo le verifiche di impianto e profilo. Le modifiche al routing o a CH5
   richiedono un nuovo armo. Evita lampeggiamenti con persone fotosensibili.
7. In 02 trovi Prova soltanto PAR, Prova soltanto teste confermate e
   Rapporto accenti e CH5. Il rapporto distingue ultimo frame e ultimo
   impulso inviati dal driver. Con la patch iniziale CH5 delle due teste
   corrisponde agli indirizzi 65 e 85. Un valore TX non misura la luce.

COME CAMBIA LA REGIA
La regia digitale tiene ogni disegno per quattro battiti. Il dimmer reagisce
più rapidamente della dissolvenza cromatica. Equilibrato cambia colore ogni
quattro battiti, Dinamico ogni due. La velocità dei disegni non modifica
la frequenza fisica di CH5. Solo drop intensi esclude lo strobo digitale.
Le coppie coordinate di colori si possono disattivare in 04B.
In pausa Pulse Music passa ad Atmosfera se la regia è in esecuzione.
Gli effetti live precedenti restano sospesi durante Atmosfera. Controlla
che il livello di transizione e il master siano maggiori di zero. Alla
ripresa torna il brano. La regia digitale indipendente segue invece il PC.

LUCI ESP FISSE
09 Tasti · DMX + ESP > seleziona un tasto > TUTTE FISSE · ON / OFF >
Assegna / sostituisci tasto. Usa un tasto libero, con CUCINA e MOBILE
online e armati. Prima pressione accende le luci partecipanti, seconda
pressione restituisce il controllo alla regia o spegne in manuale.
CH7 e le uscite extra restano separati. Blackout e perdita di collegamento
annullano il comando fisso. Si salva l'associazione, non l'accensione.

Gli ESP seguono la scena di attesa se attiva, salvo comando fisso.
La possibilità di disattivare Atmosfera in pausa si trova in 04B.

TESTE SOSPESE E MURO
1. Lascia disarmato il laser, scollega l'uscita DMX e seleziona una testa
   sul palco. Apri Limiti pan / tilt. Ripeti per ogni testa.
2. Capovolta ruota la simulazione di 180 gradi intorno all'asse frontale.
   La corrispondenza con la stanza va verificata sul modello reale.
   Inverti PAN e Inverti TILT cambiano invece i comandi DMX nel settore
   selezionato. Evita una seconda inversione se è già configurata sul faro.
3. Imposta i minimi e massimi fisici sui due assi escludendo il muro.
   Il margine interno si sottrae a entrambi i lati di ciascun intervallo.
   Per esempio 20–80 con margine 5 consente 25–75. Un asse con min=max
   resta fisso sul valore DMX rappresentabile più vicino.
4. Muovi i cursori della prova virtuale, controlla il valore DMX e salva.
   Verifica anche dopo aver riaperto lo show, prima di usare la regia.
5. Il software limita i comandi finali di controllo, anche in blackout.
   Non misura il muro, la posizione del faro, la traiettoria o l'inerzia.
   Il reset meccanico all'accensione, le modalità interne, la perdita DMX
   e i movimenti tra due posizioni possono uscire dal settore previsto.
   Se il faro può urtare il muro, fai correggere prima il montaggio.
   Verifica sul posto senza pubblico, laser disarmato e con luce oscurata.
   Per un montaggio sospeso segui il manuale del modello e fai verificare
   fissaggi, distanze e campo libero da un tecnico qualificato.

IMPOSTAZIONI > MUSICA · REGIA > 04B
Equilibrato è il profilo digitale iniziale. Morbido allunga le dissolvenze,
riduce i cambi di colore e distanzia gli accenti. Dinamico accelera i disegni.
Il passo minimo ESP agisce sulla regia digitale. Il silenzio spegne subito.
Su Pulse, Spatial e Hybrid allargano gli strobo singoli ai PAR disponibili.
Per i drop sono selezionati di base tutti i PAR abilitati. I gruppi e le selezioni
esplicite restano prioritari. Lo strobo richiede l'armo di sessione.
Music è la modalità iniziale del laser. Il canale fisico riparte disarmato.
Puoi cambiare la modalità iniziale in 04B. Salva e riavvia per verificarla.
Non dirigere il laser verso il pubblico. Verifica prima il profilo DMX.

PULSE MUSIC
1. Sul player abilita il servizio locale e il consenso per l'analisi.
2. In Musica · Pulse Music imposta localhost:18765 o l'IPv4 privata del PC
   con il player, la porta effettiva e il token di 43 caratteri del player.
3. In 03 Coda / Analisi prepara il brano e controlla che la traccia sia
   pronta. Per l'analisi serve FFmpeg nel PATH. Se manca, puoi usare
   winget install --id Gyan.FFmpeg --exact
   quindi riapri la sessione Windows. L'analisi Python è facoltativa.
   CONFIGURA-ANALISI.ps1 nella cartella del programma prepara librosa
   se Python è già disponibile. Il player Pulse Music è separato.
4. In 12 Regia · Audio digitale scegli l'uscita che riproduce la musica
   e la modalità ESP + DMX. Per il passaggio automatico attiva il fallback.
   Avvia la regia indipendente solo se vuoi ignorare la timeline Pulse.
5. Se manca lo strobo controlla la barra Sessione, il profilo, il master,
   le esclusioni individuali, il collegamento USB-DMX e il Monitor DMX.
   Armo ESP e strobo DMX sono indipendenti. Un vero disarmo va riconfermato.

DISINSTALLAZIONE
Usa App installate di Windows. Le preferenze, gli show e gli abbinamenti
sono conservati. Sono separati anche il player, FFmpeg e Python.
