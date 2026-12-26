# PulseLight + NEXUS 2.3.3 RC1 — FIX test NXL2 / UI stall

## Causa blocco installazione

Il test `NexusIntegrationTests/NexusLinkRecovery.cs` era ancora scritto
per la vecchia regola «UI stall -> OFF + disarmo».
La versione 2.3.3 ha cambiato espressamente la regola di un ritardo
momentaneo dell'interfaccia Windows: **inviare KEYS=0 per lasciare le uscite
buie senza perdere l'armo volontario**. Il test era quindi obsoleto e
interrompeva una compilazione .NET riuscita.

## Correzione

Aggiornato solo `NexusIntegrationTests/NexusLinkRecovery.cs`:

1. Un blocco UI invia il comando `KEYS` con maschera zero e non un `OFF`.
2. Il blocco prolungato mantiene l'uscita a zero e non cancella l'armo.
3. Al ritorno dell'interfaccia i vecchi canali non si riaccendono da soli.
4. Un comando nuovo può riaccendere le luci senza dover riarmare.
5. Il comando di disarmo esplicito continua a usare `OFF`, a ripeterlo
   in assenza di ACK e a non inviare `PING` durante l'OFF pendente.
6. Uno stato UDP obsoleto non può riattivare la scheda; una perdita reale
   di comunicazione cancella comunque lo stato di autorizzazione.

**Non è stato modificato il codice di produzione** (`Core`, `PulseLight`,
`NEXUS-FIRMWARE`) o il funzionamento di regia, DMX, ESP, fumo o laser.

## Controlli

- Test Python di integrazione precedenti: superati.
- Analisi matematica di regia A/B/C: superata.
- Confronto di integrità: tutti i file di origine sono identici tranne
  il test NXL2, con questo documento aggiunto.
- **La compilazione C# su .NET 10 e l'esecuzione di NexusIntegrationTests
  non sono disponibili in questo ambiente**: devono essere verificate
  sull'installazione Windows.

## Installazione

1. Estrarre questo archivio in una cartella nuova.
2. Avviare `AVVIA-INSTALLAZIONE.cmd`.
3. Non aggiornare i firmware ESP: la correzione riguarda il solo test.
4. Conservare il progetto precedente finché il collaudo non è completo.

I limiti di sicurezza dei relè e le protezioni hardware restano invariati.
