# PulseLight + NEXUS 2.2.5 RC1 — ESP32 rapidi, effetti nuovi e fumo CH7

**Base:** archivio fornito `PulseLight_NEXUS_2_2_4_RC1_Windows11.zip`. Non sono state modificate le chiavi NXL2, i GPIO o le reti Wi-Fi salvate. Gli script di installazione originali rimangono disponibili. Non sono inclusi file privati.

## Luci ESP: perché gli effetti sembravano molto lenti

La precedente regia emetteva i comandi **solo sui beat interi**. A 80 BPM un beat dura 750 ms, anche quando il limite reale dei relè è 340 ms. Ora, quando il riconoscimento del beat è affidabile, la regia utilizza anche suddivisioni del beat rispettando sia il valore scelto nelle impostazioni sia il gap effettivamente letto dai dispositivi. Le scene si alternano anche più spesso e i pattern automatici cambiano fra le frasi musicali.

**Otto pattern aggiunti**, visibili nell'editor della traccia: `VorticeRapido`, `FlashDrop`, `ZigZag`, `Triplette`, `Tunnel`, `Diagonali`, `BattitoDoppio`, `MobileKick`.

Sui **drop automatici**, i primi ~2,2 secondi prevedono un breve effetto di lampi a gruppi di relè e impatto a sei cassoni; poi passa a una sequenza a contrasto/movimento. Non è uno strobo elettronico continuo: le lampade DMX rimangono l'unica soluzione per uno strobo realmente rapido. Ripetere commutazioni con relè meccanici sotto carico può ridurne la vita utile; verificare specifiche di relè e lampade prima di scegliere 340 ms.

**Importante:** il nuovo pulsante «Controlla e imposta relè 340 ms (ESP disarmati)» nella scheda *Luci / regia* serve se il gap salvato nelle schede è ancora 1000 ms o più. Non cambia la velocità dei relè senza conferma dell'operatore, richiede entrambi gli ESP online e disarmati e preserva polarità, canali, microfono, timeout, limiti fumo e pairing. Dopo la conferma, riarma le schede e prova gli effetti. Se la tua scheda/impianto non è adatto, non ridurre il gap.

## Fumo ESP-CUCINA / CH7

- La regia ora rileva il **passaggio reale** sulla cue di inizio drop anche quando un aggiornamento grafico arriva in ritardo: non è più necessario trovarsi entro la vecchia finestra di 180 ms.
- Dopo un cambio brano o ritorno indietro, il rilevamento viene ripristinato. Salti grandi nel timecode non devono avviare accidentalmente il fumo.
- Tutti i comandi fumo (`Configurazione`, `EROGAZIONE BREVE`, `MANUALE`) aspettano e mostrano la **conferma/rifiuto del firmware ESP**, invece di considerare un semplice accodamento un successo.
- Il pannello *Fumo / CH7* mostra ONLINE/ARMATO, stato fisico di CH7 confermato, limite di erogazione, pausa residua ed eventuale errore.
- **Protezione aggiunta al firmware:** comando manuale con massimo `FogMax` e pausa tra due erogazioni (come l'automatico). Una sospensione del ciclo ESP non può lasciare CH7 indefinitamente attivo perché un timer hardware separato interrompe l'uscita.
- CH7 non è mai aggiunto alle maschere delle sei luci musicali; CH8 rimane extra indipendente. Il fumo mantiene conferma locale di sessione e l'interruttore di abilitazione solo sui drop.

**Perché un drop potrebbe NON erogare comunque:** «Fumo sui drop» non abilitato, consenso di sessione non selezionato, ESP non armato/online, pausa residua, durata superiore al limite impostato nella scheda, traccia senza drop riconosciuto, salto del cursore o fumo già in uso. Il pannello mostra risposte e stato per distinguere queste cause da un problema di cablaggio. Il relè CH7 deve azionare solo l'ingresso di **comando remoto previsto dal produttore**, non l'alimentazione della macchina. Controllare manuale, ventilazione, allarmi e presenza di persone prima di ogni collaudo.

## Compila e installa su Windows 11

1. Estrai **tutta** la nuova ZIP. Mantieni il tuo `abbinamento.json` originale sul PC, **non** condividerlo e non rigenerare le chiavi.
2. Per applicazione Windows, esegui `AVVIA-INSTALLAZIONE.cmd` oppure da PowerShell `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\COMPILA-E-INSTALLA-UNIFICATO.ps1`.
3. Per applicare anche il limite di sicurezza **del firmware fumo**, aggiorna almeno ESP-CUCINA. Per entrambi gli ESP puoi usare `AGGIORNA-SOLO-ESP.ps1`, che domanda il file originale di abbinamento e le porte COM. Scollega i carichi dai relè prima del flash, non usare Erase All Flash. Non viene aggiornato nulla fisicamente scaricando questo pacchetto.
4. Apri **NEXUS / ESP32 → Rete / abbinamento**, collega le due schede, controlla il gap hardware, poi esegui l'armo esplicito solo dopo la verifica dei collegamenti.
5. In **Luci / regia**, imposta 340 ms soltanto se compatibile con i tuoi relè. Prepara la traccia; scegli eventualmente i nuovi pattern nell'editor.
6. In **Fumo / CH7**, verifica stato e limiti, dai il consenso della sessione, prova prima `EROGAZIONE BREVE (1 s)` e osserva risposta e CH7. Poi abilita «cue automatici sui drop» e controlla su un brano con drop già preparati.

## Test effettivamente eseguiti in questo ambiente

- `g++` su `NEXUS-FIRMWARE/tests/safety.cpp`: **PASS**, inclusi timeout del comando manuale, pausa, on/off di emergenza e rollover.
- `g++` su `NEXUS-FIRMWARE/tests/wifi_profiles.cpp`: **PASS**, incluse le reti NVS e la non esposizione password.
- Python statici: `Analysis/test_nexus_device_settings.py`, `Analysis/test_nexus_firmware_wifi_list.py`, `Analysis/test_nexus_wifi_visibility.py`, `Analysis/test_wpf_nexus_editor_pairing.py`, `Analysis/test_wpf_session_parent.py`, `Analysis/test_stage_math.py`: **PASS**.
- Nuove prove runtime C# aggiunte a `NexusIntegrationTests/Program.cs`: intervalli minimi, effetto drop, rilevamento crossing, seek, ripetizioni, separazione CH7/CH8.
- **Non è stata possibile la compilazione WPF né dei binari ESP32** in questo ambiente privo di .NET 10 e PlatformIO con toolchain Espressif. Il test hardware effettivo richiede i tuoi dispositivi. Il pacchetto è sorgente da compilare, non EXE/firmware già collaudati.
- Alcuni test Python storici di `NEXUS-FIRMWARE/tests` puntano ancora ai percorsi `NEXUS-FIRMWARE/nexus/` anziché `NEXUS-RIFERIMENTO/nexus/` e a vecchi marcatori firmware; non sono test della release WPF attuale e falliscono anche senza le modifiche 2.2.5. Non sono stati nascosti o dichiarati riusciti.

Se l'installazione WPF si arresta, conserva `BUILD-UNIFICATO.log` e `UI-SMOKE.log`: lo script non installerà una build che non supera i suoi controlli.

## Correzione del test di installazione (2.2.5 RC1 FIX)

Se l'installazione della precedente 2.2.5 si interrompeva con
`NEXUS REGRESSION: No drop event available for smoke regressions`,
si trattava di un **errore nella preparazione del test**, non di un errore
di compilazione WPF: il file audio sintetico usato dal test produceva
colpi regolari senza un vero aumento di energia al secondo 8. Il DSP
non ha quindi correttamente inventato un drop solo perché il settore
coarse era marcato `Drop`.

Il test ora aggiunge esplicitamente una **mappa di annotazione valida**
(schema 2, drop a 8 secondi), verifica che sia elaborata nello score e
poi esegue tutte le prove di effetto rapido, CH7/CH8 e attraversamento
del drop. Non è stato disabilitato alcun controllo e non sono stati
modificati algoritmi, firmware, limiti dei relè o impostazioni del fumo.

Estrai tutto il nuovo ZIP in una cartella pulita e avvia
`AVVIA-INSTALLAZIONE.cmd` come prima. Nessun aggiornamento ESP32 è
necessario **per questa sola correzione del test**.

La nuova suite C# va compilata ed eseguita sul tuo Windows con .NET 10;
questo ambiente non ha a disposizione l'SDK .NET 10 per eseguire il test.
