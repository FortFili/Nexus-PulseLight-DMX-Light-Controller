# Collaudo fisico — 2.2.5 RC1

Non energizzare luci o macchina del fumo durante compilazione/flash. Verifica prima cablaggio e contatti con strumenti appropriati e con i carichi scollegati.

## Effetti
1. ESP-CUCINA e ESP-MOBILE online. Controlla parametri reali (`Gap`) prima di modificare nulla.
2. Disarma, imposta 340 ms solo se il tuo hardware lo consente, conferma ACK sui due ESP, riarma.
3. Prova scena manuale CUCINA ON/OFF. Se anche il comando manuale ha molto ritardo, controlla rete, segnale/ACK e `Gap`; non dipende dal BPM.
4. Prepara un brano lento (70–90 BPM), abilita regia, verifica più cambi per beat tramite suddivisioni affidabili. Su una traccia con bassa confidenza i cambi possono rimanere più lenti.
5. Assegna `VorticeRapido`, `ZigZag`, `FlashDrop`, `Triplette` a frasi separate; verifica che CH7 e CH8 non siano mai usati dalla musica.
6. Drop: sequenza di lampi a relè solo all'ingresso del drop, non strobo elettronico continuo. Verifica l'assenza di battiti dei relè eccessivi o surriscaldamento.

## Fumo
1. Usa esclusivamente il circuito di COMANDO REMOTO della macchina, nel rispetto del manuale; non usare CH7 per la sua alimentazione principale. Ventilazione e persone al sicuro.
2. Aggiorna il firmware ESP-CUCINA per ottenere timeout manuale e pausa. Verifica polarità e comando STOP a carichi scollegati.
3. Connetti e arma ESP-CUCINA. In `Fumo / CH7` conferma sessione. Prova breve erogazione; controlla risposta `CONFERMATO DALL'ESP` e uscita CH7 attiva, poi OFF.
4. Prova a ripetere subito: deve comparire un blocco/pausa, non una seconda erogazione anticipata. Verifica dopo fine pausa.
5. Verifica il comando manuale: il firmware deve tagliare l'uscita dopo il massimo configurato anche senza clic su STOP. STOP deve sempre rilasciare immediatamente.
6. Abilita cue automatici sui drop. Avvia un brano con drop pianificati e verifica la cue senza saltare la timeline. Controlla conferma e stato CH7.
7. Fai pausa, modifica la posizione temporale, togli il consenso o vai in blackout: il fumo non deve riavviarsi autonomamente.

La schermata può dimostrare l'ACK del firmware e lo stato del GPIO, **non** che la macchina reale emetta fumo. Se CH7 è attivo ma la macchina non parte, controlla ingresso remoto, pronto macchina, fluido, interlock, contatto normalmente aperto/chiuso e cablaggio secondo il produttore.
