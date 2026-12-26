# PulseLight + NEXUS 2.2.0 RC2 — FIX SMOKE (Windows 11)

## Problema segnalato

Compilazione Release e pubblicazione Windows x64 superate, ma `--smoke-ui` termina con `-532462766` (`0xE0434352`), eccezione CLR non gestita. Il codice non identifica da solo quale istruzione abbia generato l’eccezione.

## Correzioni apportate

- Eliminata la chiusura delle finestre impostazioni tramite callback accodate nel dispatcher durante un `ShowDialog()` annidato, esclusivamente nel percorso `PULSELIGHT_UI_SMOKE=1`. La procedura di test apre la finestra, esegue il layout e la chiude in modo deterministico.
- Ogni fase di avvio e ogni sezione delle impostazioni viene registrata in `BUILD/PulseLight-NEXUS/UI-SMOKE.trace.log`.
- Le eccezioni nell'avvio e nel dispatcher WPF vengono scritte in `BUILD/PulseLight-NEXUS/UI-SMOKE.log`, senza ignorarle e senza disattivare il test.
- Lo script stampa entrambi i registri se il collaudo non riesce e blocca ancora l'installazione.

**Non è stata modificata la regia musicale, il DMX, il protocollo NEXUS o il firmware degli ESP32.**

## Compilazione

Esegui `COMPILA-E-INSTALLA-UNIFICATO.ps1` con PowerShell 5.1 dalla cartella estratta.

## Stato delle verifiche

Correzione statica dei sorgenti e validità ZIP controllate su Linux. Non è stato possibile compilare né eseguire il test WPF su Windows in questo ambiente: la build resta da verificare su un PC Windows. Se il codice `0xE0434352` si ripresenta, il log adesso deve mostrare il tipo di eccezione e la fase coinvolta; **non considerare la build funzionante fino all'esito `OK`**.
