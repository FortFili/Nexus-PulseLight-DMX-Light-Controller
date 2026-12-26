# PulseLight + NEXUS 2.3.4 — FIX stabilità armo ESP (NXL2)

Base: `PulseLight_NEXUS_2_3_4_RC1_FIX_STROBO_DMX_TASTI.zip`.
La nuova versione mantiene anche le correzioni a strobo DMX e tasti multipli.

## Sintomo riprodotto nell'analisi dei sorgenti

L'interfaccia conferma l'armo di ESP-CUCINA e ESP-MOBILE. Dopo pochi secondi,
ESP-CUCINA può tornare ONLINE ma DISARMATO; ESP-MOBILE rimane ARMATO.

La connessione NXL2 prevede uno stato temporaneo `Verifying` quando i pacchetti
STATE non arrivano puntualmente. Il codice precedente entrava in un ramo che
inviava soltanto `OPEN` (richiesta di stato), sospendendo i `PING` di mantenimento.
`OPEN` non aggiorna `lastPing` nel firmware. Se la verifica dura abbastanza,
il firmware scade la sessione e disarma il dispositivo. Questo è un difetto
reale nel percorso di riconnessione, compatibile con le immagini; potrebbero
esistere anche cause fisiche esterne (Wi-Fi, alimentazione, interferenze).

## Correzione

- Durante `Verifying`, continua `PING` autenticato dal worker di rete.
- Nel frattempo invia `KEYS=0` (o `SET=0` se configurato) per tenere le luci spente.
- In caso di uscita fumo CH7 in corso, invia anche `FOGSTOP`.
- `OPEN` serve a recuperare lo stato, non sostituisce i `PING`.
- Se il firmware revoca realmente l'armo, l'app revoca anche l'autorizzazione
  locale e non esegue un riarmo automatico.
- Un messaggio temporaneo aiuta a distinguere perdita della telemetria da
  disarmo remoto. Il log deve essere confermato sul PC reale.

**Non vengono modificati**: firmware, valore del lease/failsafe,
CH7/CH8, polarità relè, regia DMX, limite strobo, collegamento laser.

## Installazione e collaudo

1. Chiudi PulseLight. Conserva una copia della versione che funziona.
2. Estrai questo archivio in una cartella nuova e avvia `AVVIA-INSTALLAZIONE.cmd`.
3. Verifica che il log inizi con `[NXL2-LINK] Test corretto verificato`.
4. Prima prova con le **uscite fisiche e il fumo scollegati**. Arma i due ESP,
   osserva lo stato per almeno qualche minuto, poi prova il passaggio a regia.
5. Se ritorna `DISARMATO`, leggi il nuovo messaggio nella barra NEXUS:
   `TELEMETRIA SCADUTA` indica un timeout di report; `DISARMO REMOTO` indica
   un cambiamento di stato comunicato dal dispositivo senza un OFF locale.
   Verifica anche alimentatore, cavi, Wi-Fi e lease configurato.
6. Solo dopo un collaudo sicuro riconnetti le luci. Il firmware deve
   poter spegnere le uscite su reale perdita di collegamento.

## Verifiche svolte

- PASS: test Python NEXUS 2.3.4, 2.2.7+, e nuovi controlli NXL2.
- PASS: integrazione 2.2.8, operator desk 2.3.0, device settings, music source.
- PASS: test C++ firmware `safety.cpp` e `integration_fuzz_228.cpp`:
  200 scenari simulati, 54.729 transizioni ON senza coinvolgere CH7/CH8.
- Test C# `NexusLinkRecovery.CheckRecovery` aggiornato con verifica del PING
  in `Verifying`, mask zero e diagnosi disarmo inatteso; **non eseguito qui**.
- **Non verificati** qui: compilazione .NET 10/WPF, test C# e Wi-Fi reale.

Non aumentare il timeout failsafe a caso: deve rimanere adeguato alla
sicurezza dei carichi collegati. Non usare il fumo durante la diagnosi.
