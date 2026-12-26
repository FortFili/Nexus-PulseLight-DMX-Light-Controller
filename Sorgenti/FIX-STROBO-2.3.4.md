# PulseLight + NEXUS 2.3.4 — FIX STROBO

Correzione basata su `PulseLight_NEXUS_2_3_4_RC1_FIX_CS0136_TEST_FX_Windows11.zip`.
La cartella del progetto e' differente per evitare di compilare la vecchia copia.

## Perche' compariva «STROBO: comando gia in corso»

Il messaggio e' generato da `PulseLight/StrobeDesk.cs` quando un comando manuale e' ancora attivo.
Con tasti multi-azione, un singolo tasto poteva richiedere **due volte** lo strobo DMX
(es. azione STROBO + NEXUS DMX_FLASH): la seconda richiesta veniva respinta.
Il controllo ora distingue le richieste duplicate da un guasto; la pressione composita
inoltra **una sola richiesta DMX** e conserva tutte le altre azioni non DMX.
Un'azione DUAL_FLASH in un vecchio show mantiene il comando ESP anche quando il DMX e' gia' attivo.

## Perche' il comando poteva essere invisibile

Una scena poteva avere colore nero, bianco zero, dimmer portato sopra zero e CH5 attivo:
in questo caso la lampada non emette luce. Durante uno strobo manuale esplicito, solo
se il colore corrente e' completamente nero e non esiste bianco attivo, la regia
applica un **bianco temporaneo al frame DMX**, senza modificare lo show salvato.
Il comando termina secondo la durata gia' configurata. Non sono stati aumentati
velocita', potenza, frequenza, target o autorizzazioni della parte fisica.

## Come verificare sul PC

1. Estrai questo ZIP in una NUOVA cartella ed esegui `AVVIA-INSTALLAZIONE.cmd`.
2. Prima prova in **preview**, con uscite fisiche disattivate: sessione strobo autorizzata,
   una luce PAR selezionata e un flash manuale breve.
3. Apri **Monitor DMX**: controlla dimmer, RGB e CH5 nella sezione `REQ` e `TX`.
   `REQ` e `TX` sono comandi software, **non** una misura elettrica della linea.
4. Se TX e' assente, controlla il collegamento USB-DMX; se TX e' corretto ma il dispositivo
   non lampeggia, verifica la mappatura del canale shutter CH5 sul manuale del tuo modello.
5. Solo dopo verifica le luci fisiche, evitando strobo in presenza di persone fotosensibili.

## Test

- Nuovi controlli strutturali Python per le chiamate duplicate.
- Nuovi test .NET in `NexusIntegrationTests` per la scena nera, la resa del frame
  DMX di prova e il rilascio del canale CH5.
- La compilazione .NET 10/WPF, i test .NET e i risultati hardware vanno ancora verificati
  sul PC: il container non dispone di .NET 10 o dell'impianto DMX.
- Firmware ESP, controlli CH7/CH8, armo laser e macchina del fumo non modificati.
