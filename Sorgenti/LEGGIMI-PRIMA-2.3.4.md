# PulseLight + NEXUS 2.3.4 RC1 — Console doppia, tasti multipli, nuovi FX

**Base:** PulseLight+NEXUS 2.3.3 FIX2-NXL2 (non la vecchia 2.3.3 senza correzione). Firmware ESP invariato.

## Interventi principali

1. **Tastiera unificata:** il tasto può contenere fino a 8 azioni ordinate, salvate nell'unica mappa `Show.Shortcuts`. Premi `+ Aggiungi al tasto` per aggiungere un'azione al tasto già configurato, o `Sostituisci tutto` per rimpiazzarle. È possibile combinare luci/cassoni ESP, effetti NEXUS, effetti DMX, scene e strobo. Non sono ammesse due copie della stessa azione; i comandi globali STOP e DUAL_FLASH non sono ammessi *dentro* una macro (sono disponibili individualmente). ESC resta blackout. Per gli strobo momentanei, rilasciando il tasto cessa il comando.
2. **Console 2**: premi il pulsante in alto, quello nella barra sinistra oppure **F8**. Si apre un secondo monitor operatore con diagnostica sorgente, stato ESP, DMX e accessi rapidi alle pagine del programma. Entrambe le finestre condividono la *stessa* sessione: nessun secondo collegamento DMX, nessun altro worker ESP, nessun secondo audio player.
3. **Menu più chiaro:** sezioni DMX e NEXUS raccolte in due gruppi espandibili. Parametri hardware ancora nelle Impostazioni.
4. **Quattro nuovi effetti DMX:** Bass Kick, Prism Shift, Side Cut e Head Weave, disponibili nel banco FX e tra le azioni assegnabili ai tasti. Conservano intensità massima e vincoli di movimento impostati.
5. **Diagnostica battito:** contatore battiti, frazione di battuta, BPM e confidenza nel monitor della regia. Affinata l'alternanza dei colori del fallback digitale tra i battiti. Il clock di Pulse Music rimane prioritario dove previsto e la regia digitale indipendente rimane separata.
6. **Laser:** le funzioni fisiche e l'armo non vengono alterati. La console secondaria mostra lo stato della regia ma non crea comandi laser non autorizzati. Restano valide le protezioni CH7/CH8, fumo, relè, DMX e blackout.

## Installazione

1. Conserva la versione di PulseLight che funziona sul tuo PC e i file show/abbinamento. **Non sovrascrivere** la cartella precedente.
2. Estrai questo archivio in una nuova cartella, entra in `PulseLight-NEXUS-2.3.4-RC1` ed esegui `AVVIA-INSTALLAZIONE.cmd`.
3. L'installer costruisce Core/WPF con .NET 10, esegue test C# e Python e uno smoke test grafico. Se fallisce, **non considerare il programma installato**: conserva il log `BUILD-UNIFICATO.log`.
4. Premi F8 per la console 2. Apri **09 · Tasti** e costruisci una combinazione (es.: CH1 cucina + CH2 cucina + Bass Kick), salva, chiudi/riapri e controlla che rimanga.
5. Per la prova con uscite fisiche, inizia con carichi scollegati, blackout e armo disattivato. Collega l'impianto solo dopo aver verificato polarità e comandi di arresto. Non aumentare la frequenza dei relè senza la specifica del tuo modulo.

## Limiti del collaudo

L'ambiente di preparazione **non ha .NET 10 / WPF su Windows**. I controlli Python e i test C++ di sicurezza sono stati eseguiti, ma compilazione, smoke test grafico, controllo tastiera sulla finestra secondaria e misure hardware reali vanno eseguiti sul tuo Windows. Non è stato svolto un audit manuale di *ogni* riga del progetto: sono stati esaminati e testati i percorsi modificati e le aree critiche note. Questa è una **RC1**, non una release certificata finale.
