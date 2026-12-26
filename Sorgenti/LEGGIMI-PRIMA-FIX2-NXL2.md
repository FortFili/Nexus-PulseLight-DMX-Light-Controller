# PulseLight + NEXUS 2.3.3 RC1 — FIX2 NXL2

## Perché il precedente test ricompariva
Il vecchio ZIP della 2.3.3 conteneva l'asserzione `UI stall must disarm` alla riga 77 di `NexusIntegrationTests/NexusLinkRecovery.cs`. Il precedente ZIP FIX invece aveva già eliminato completamente quell'asserzione. Se Windows mostra ancora quel messaggio, sta leggendo i vecchi sorgenti: quasi certamente è stato estratto in una cartella sovrapposta o si è riavviato il vecchio installer.

## Procedura corretta
1. Non cancellare i tuoi abbinamenti ESP né la versione funzionante. Chiudi PulseLight.
2. Estrai questo ZIP in una nuova cartella, **senza copiare o fondere i file** con la cartella `PulseLight-NEXUS-2.3.3` precedente.
3. La cartella interna deve chiamarsi **`PulseLight-NEXUS-2.3.3-FIX2-NXL2`**.
4. Apri **questa** cartella ed esegui `AVVIA-INSTALLAZIONE.cmd`.
5. Nel log, PRIMA di `[1/6]`, devi leggere `[FIX2-NXL2] Test corretto verificato`.
6. L'installer pulisce automaticamente la build di `NexusIntegrationTests` prima di eseguirla.

SHA-256 del test corretto: `ABF16D68EE706E7F8E2A1FFEFA421836474FF613B50023F79B43736C9337E4DA`.

## Verifica manuale PowerShell (facoltativa)
Da dentro la nuova cartella:
```powershell
Get-FileHash .\NexusIntegrationTests\NexusLinkRecovery.cs -Algorithm SHA256
Select-String -Path .\NexusIntegrationTests\NexusLinkRecovery.cs -Pattern 'UI stall must disarm'
```
Il primo comando deve corrispondere all'hash qui sopra; il secondo non deve produrre risultati.

## Comportamento verificato dai nuovi assert (la build C# richiede Windows)
- Su stall della UI: invio `KEYS=0`, senza inviare `OFF` e senza cancellare l'armo.
- Alla ripresa: nessun ripristino automatico delle vecchie luci; nuovo comando consentito solo secondo le normali autorizzazioni.
- Su `OFF` esplicito: disarmo immediato e ritrasmissione fino alla conferma; timeout Wi-Fi e watchdog ESP restano attivi.
- CH7 fumo e CH8 restano fuori dalle maschere musicali.

Non sono stati modificati firmware o comportamento delle uscite. E' stato aggiornato soltanto lo script di installazione, aggiunto questo documento e rinominata la cartella per distinguere il FIX2 dal vecchio progetto.
