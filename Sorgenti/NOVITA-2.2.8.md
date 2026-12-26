# PulseLight + NEXUS 2.2.8 RC1 — integrazione incrementale dal 2.2.7

## Codice confrontato con NEXUS 3.8.0 originale

- `nexus/classic.py`, `nexus/effects.py` (sequenze storiche), `nexus/relay_guard.py`
  (limiti e profili meccanici), `nexus/ui.py` (tasti hold/release) e `nexus/director.py`
  (cadenza e drop) sono stati studiati come riferimenti.
- Restano **unici** il lettore/timecode di Pulse Music, il motore musica/FFmpeg di PulseLight,
  il mixer DMX e il client NXL2 autenticato. **Nessun secondo processo NEXUS in esecuzione.**

## Nuove funzioni

- 23 pattern ispirati ai motivi del programma NEXUS originale, oltre a quelli già presenti.
  Sono reinterpretazioni **deterministiche** per la temporizzazione su relay: non equivalenze
  1:1 dei generatori Python originali con tempi variabili.
- Sezione NEXUS → Luci/regia: scelta destinatario *singolo CH1…CH6*, tre cassoni,
  tutte le luci o gruppo mobile; effetto e velocità impostabili separatamente per ESP.
- Nel palco NEXUS, selezione di un cassone: ON/OFF e FLASH/STOP per ciascuna delle sue
  due luci; per il mobile, gruppo CH1 reale (quattro lampadine sullo stesso contatto).
- Configurazione tasti **nel sistema già esistente** `Tastiera / Performance`: CH1–CH6,
  tre cassoni, mobile, tutte ON momentaneamente, FLASH momentaneo limitato a 4 s,
  STOP, effetti NEXUS. Un tasto non può pilotare contemporaneamente scene DMX e ESP,
  poiché entrambi usano `ShortcutMap` e lo stesso file show.
- I tasti momentanei rilasciano al KeyUp e quando la finestra perde il focus; in AUTO
  vengono bloccati, così il clock musicale rimane il solo proprietario delle uscite.
- Diagnostica timeline NEXUS: BPM locale e tempo corrente/durata della partitura.

## Limiti e importanti verifiche

- `ffmpeg` decodifica l'audio già scaricato da Pulse Music in PCM; la durata deriva dai
  campioni decodificati. Il *clock live* è quello di Pulse Music, non il processo FFmpeg.
  Nessun secondo playback è stato introdotto, proprio per evitare disallineamenti.
- Il firmware NXL2 originale rimane **inalterato**; i limiti impostati dagli ESP vengono
  rispettati. Nessun programma può garantire strobo a pochi ms con relè meccanici.
- CH7 fumo e CH8 extra cucina restano esclusi dalle maschere effetti, così come CH2 extra mobile.
- Non sono stati verificati su hardware reale relè, lampeggi, DMX o fumo.
- Questa revisione non pretende di aver portato ogni modulo del NEXUS Python 3.8:
  quelli non compatibili con il modello unico di PulseLight richiedono ulteriore migrazione.

## Installazione

Estrai in una cartella nuova. Avvia `AVVIA-INSTALLAZIONE.cmd` su Windows 11.
Prima di armare i relè verifica carichi e collegamenti. Per uso visivo di strobo
prestare attenzione alla fotosensibilità delle persone presenti.
Le chiavi dell'abbinamento non vengono incluse nel pacchetto.

## Verifiche automatizzate eseguite in ambiente di sviluppo

- `Analysis/test_nexus_228.py`: 78 controlli statici (23 enum, 23 pattern, tasti, luci singole, clock, protezioni).
- `Analysis/test_nexus_227.py`: 26 controlli del contratto sorgente.
- `Analysis/test_nexus_device_settings.py`, `Analysis/test_sequence_math.py`,
  `Analysis/test_wpf_nexus_editor_pairing.py`, `Analysis/test_nexus_firmware_wifi_list.py`: tutti superati.
- Test C++ `NEXUS-FIRMWARE/tests/safety.cpp`: superato.
- Nuovo `NEXUS-FIRMWARE/tests/integration_fuzz_228.cpp`: **200 scenari deterministici**,
  oltre 54.000 riaccensioni simulate, nessun accesso effetto a CH7/CH8.
- Il progetto `NexusIntegrationTests` include verifiche C# aggiunte per i pattern e
  le mappature dei tasti. Queste **non sono state eseguite** perché nel container manca .NET 10.

## Funzioni del NEXUS Python 3.8 non ancora replicate

- Il loopback audio WASAPI digitale, la selezione della scheda di uscita specifica
  e la correzione di fase del beat in tempo reale (fino a 90 ms nel vecchio NEXUS)
  non sono portati qui. La regia mantiene il clock Pulse Music con analisi FFmpeg,
  evitando di introdurre un secondo proprietario del tempo.
- I generatori Python originali non sono copiati 1:1: sono stati adattati 23
  pattern per le sei uscite cucina e il gruppo mobile. Le funzioni storiche di
  regia Python non migrate non vanno considerate già equivalenti.
- La tastiera usa i tasti rimappabili A-Z e 0-9 di PulseLight; non è stata aggiunta
  una scorciatoia globale SPAZIO che potrebbe interferire con altri comandi.

**Per la prima prova** utilizzare CH1–CH6 con lampade e relè compatibili, velocità
conservativa, modalità manuale, e verificare fisicamente il blackout. La velocità
software (worker ~12 ms) NON è la frequenza garantita di commutazione dei relè.
Nessun firmware è stato reso più permissivo per ottenere stroboscopia veloce.
