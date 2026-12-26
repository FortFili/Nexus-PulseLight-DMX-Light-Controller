# PulseLight + NEXUS 2.3.3 RC1 — regia digitale indipendente e bilanciamento

Base: 2.3.2 RC1. Sono modificate solo le sorgenti PC; firmware ESP originale conservato.

## Cambio di modalità
- La pagina Regia / Audio digitale contiene ora il comando **REGIA DIGITALE INDIPENDENTE**: ascolta l’uscita Windows senza chiedere a Pulse Music brano o timeline. Il pulsante della regia Pulse non può subentrare fino all'arresto della modalità indipendente.
- Il fallback automatico dalla regia Pulse Music rimane una scelta distinta; se una timeline valida esiste, la regia precomposta resta proprietaria dei dispositivi.
- In modalità digitale indipendente i cambi di stato o la perdita della connessione Pulse Music non arrestano lo show digitale.

## ESP e sicurezza
- Un blocco UI di oltre 850 ms non esegue più automaticamente un disarmo. Il worker invia invece un comando di **uscite buie**, e un arresto fumo. La perdita del collegamento reale, il timeout lease sul firmware, il blackout e il disarmo manuale continuano a spegnere la scheda; dopo una vera disconnessione serve il normale armo esplicito.
- L’armo laser già confermato non viene cancellato dal solo cambio di sorgente. In regia digitale e durante l’attesa la modulazione CH10 è comunque zero; il blackout/disarmo lo disattivano come prima. NON puntare mai i laser verso persone.
- Il motore conserva le maschere CH1–6 cucina e CH1 mobile. CH7 fumo e CH8 extra rimangono esclusi dagli effetti.

## Bilanciamento DMX digitale
- I PAR hanno rotazione dei ruoli: protagonista, risposta e accompagnamento. La rotazione dipende da energia e battiti live. Le teste hanno intensità e movimento indipendenti, sempre condizionati all'armo fisico e ai limiti di pan/tilt già calibrati.
- Nessun aumento arbitrario della velocità dei relè: il minimo firmware vince sempre.

## Controlli
- `Analysis/test_nexus_233.py` verifica presenza dei contratti sorgente e casi deterministici, ed è aggiunto all'installer.
- Le suite preesistenti vanno eseguite su Windows con .NET 10; questi test Python NON sostituiscono il collaudo di uscita WASAPI, DMX e ESP32 reali.

## Istruzioni
1. Conserva la versione funzionante, estrai questo pacchetto in una nuova cartella.
2. Avvia AVVIA-INSTALLAZIONE.cmd e controlla che tutti i test C# e Python passino.
3. Con le uscite fisiche spente, verifica Regia / Audio digitale in modo esclusivo, poi prova il passaggio a Pulse Music, blackout e disarmo.
4. Solo con l'impianto in condizioni sicure verifica l'esatta risposta delle singole luci. Nessun aggiornamento firmware richiesto.
