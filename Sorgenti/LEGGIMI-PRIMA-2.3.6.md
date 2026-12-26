# PulseLight + NEXUS 2.3.6 RC1 — Console 2 e regia digitale

Base: 2.3.5 RC1, senza modifiche al firmware ESP32.

## Console 2
- Dashboard dedicata all'operatore, stesso motore della finestra principale.
- Stato di sorgente/clock, ESP-CUCINA e MOBILE, DMX, contatori e livelli audio WASAPI.
- Avvio regia Pulse Music o regia digitale esclusiva, arresto digitale, blackout sicuro, rilascio manuale strobo e FX ESP.
- Scene rapide e riepilogo delle associazioni tasti; modifica completa nella finestra principale.
- Stile, destinazione ESP/DMX e dinamica audio modificabili direttamente nella seconda finestra.
- Apertura con F8; nessun secondo timer musicale, link ESP, trasmettitore DMX o registratore WASAPI.

## Regia digitale
- Profili precedenti conservati; aggiunti Breakbeat (controtempi) e Trance (onde progressive).
- Accenti localizzati alla luce protagonista/risposta, in modo distinto per kick, rullante e alte frequenze.
- Nuove traiettorie dedicate ma vincolate all'armo di movimento e ai limiti calibrati.
- Silenzio: dimmer, ring, white a zero; CH7 e CH8 esclusi dalla musica.
- Non vengono modificati laser fisico, conferme di armo, fumo, firmware, limiti relè.

## Installazione e test
1. Estrai lo ZIP in una NUOVA cartella, conservando la versione funzionante.
2. Avvia AVVIA-INSTALLAZIONE.cmd. Le regressioni statiche e i test C# bloccano l'installazione in caso di errore.
3. Verifica prima in anteprima senza carichi, poi il secondo monitor e le transizioni fra le due regie.
4. Testa il comportamento del silenzio reale, audio di altre applicazioni e la connessione ESP instabile.

**Limiti:** l'ambiente di preparazione non permette la compilazione WPF/.NET 10 e non può collaudare ESP, DMX o WASAPI reali. I nuovi test C# inclusi vanno eseguiti su Windows prima di considerare questa RC pronta per lo spettacolo. La Console 2 non permette il riarmo automatico del laser o degli ESP.
