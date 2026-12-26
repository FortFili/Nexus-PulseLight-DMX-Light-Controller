# PulseLight + NEXUS 2.3.0 RC1 — Console operatore

**Base:** PulseLight_NEXUS_2_2_9_RC1_FIX_VERSIONE_TEST_Windows11.zip. **Non** deriva dalla successiva 2.2.9 RC2 polarità CH7/CH8, che l'utente ha scartato.

## Nuova navigazione a sinistra

Le prime cinque voci restano dedicate a Palco/Live, Regia musicale, Coda/Analisi, FX/Performance DMX e Scene/Look. Sotto compare la sezione **NEXUS / ESP32**, con sei pagine autonome:

- **06 ESP Console:** stato e collegamenti alle pagine dell'operatore.
- **07 ESP Luci:** sei CH di ESP-CUCINA individuali, tre cassoni, tutte le luci e gruppo mobile, con ON/OFF manuale.
- **08 ESP Effetti:** effetti organizzati per categorie (strobo, NEXUS storici, classici, tutti), bersaglio singolo/cassone/gruppo, velocità live e accenti sui DROP.
- **09 ESP Tasti:** mappatura nel medesimo registro delle scorciatoie DMX; importazione facoltativa dei tasti classici solo se liberi.
- **10 ESP Fumo:** comandi separati per CH7 e consenso all'abbinamento memorizzato; limiti del firmware conservati.
- **11 ESP Extra:** solo manuale, CH8 di CUCINA e CH2 di MOBILE. Quando AUTO prende il controllo, il latch manuale è azzerato.

Nelle **Impostazioni** rimangono Wi-Fi, file privato di abbinamento, firmware, limiti relè, microfoni, configurazione della durata/pausa fumo, nomi delle uscite e armo fisico. Nessuna seconda regia, secondo player o driver DMX è stato aggiunto.

## Migliorie alla regia

- Accenti ESP opzionali nei **primi 1,5 s dei DROP**, con impostazione del passo richiesto 100 / 150 / 200 / 340 ms. I piani di CUCINA e MOBILE sono indipendenti e rispettano ciascuno il **minimo confermato dall'ESP**.
- Il clock usato rimane quello Pulse Music e dei brani analizzati; l'ESP viene campionato dal worker di rete, non dal timer grafico WPF.
- Bottone strobo manuale CUCINA **con limite 4 secondi** e ritorno alle luci manuali spente; CH7 e CH8 non sono inclusi nelle maschere luce.
- L'ingresso in AUTO azzera le uscite extra rimaste attive in manuale.
- Corretto un errore possibile: passo DROP più lento del passo complessivo della partitura faceva fallire la costruzione dei cue.

**Importantissimo:** i 100 ms sono un passo massimo richiesto dal software, non il tempo di risposta garantito del relè. Un ON/OFF con fase da 100 ms produce al massimo circa 5 lampi completi al secondo. Relè meccanici e carichi possono non sopportare commutazioni ripetute simili; evitare la prova sotto carico se non si conoscono le specifiche. Non aumentare la frequenza senza hardware idoneo. La regia DMX conserva il suo sistema strobo preesistente; non sono stati sbloccati shutter laser o macro per simulare strobo.

## Test e limitazioni

Sono previste prove automatiche nel file `COMPILA-E-INSTALLA-UNIFICATO.ps1`, incluso `Analysis/test_nexus_operator_230.py` che controlla la nuova struttura. I test statici non sostituiscono la compilazione WPF né la prova fisica. Il caricamento sugli ESP non è necessario: **firmware invariato**.

Non è ancora confermata la parità funzionale completa con NEXUS 3.8.0: in particolare il loopback digitale WASAPI con correzione di fase in tempo reale, l'editor storico delle nove tracce e alcune impostazioni musicali originali non sono migrati integralmente. Queste funzioni non vanno duplicate senza prima unificare completamente il motore della regia. Anche la frequenza reale dei relè e le latenze Wi-Fi vanno misurate sull'impianto.

## Installazione sicura

1. Chiudere PulseLight. Conservare una copia funzionante della precedente versione e del file `abbinamento.json` (segreto, **non** incluso nello ZIP).
2. Estrarre lo ZIP in una cartella nuova. Eseguire `AVVIA-INSTALLAZIONE.cmd`.
3. Il programma compila prima WPF .NET 10, testa il Core, pubblica il Windows x64, esegue smoke test grafico e regressioni Python.
4. Aprire la nuova sezione **NEXUS / ESP32** nella barra sinistra; prima provare con i carichi dei relè scollegati.
5. Non caricare nuovamente il firmware per questa release. Se i pulsanti o il DMX si comportano diversamente dalle aspettative, interrompere il collaudo e leggere `BUILD-UNIFICATO.log`.

**La versione va considerata RC1 da collaudare, non una release definitiva certificata.**
