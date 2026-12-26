# PULSE / NEXUS 2.2.2 RC1 — Firmware rete ESP

Questa versione parte da **2.2.1 FIX RETI ESP**, non ricrea le chiavi di abbinamento e non modifica il controllo musicale. Aggiunge un elenco **di sola lettura** degli SSID memorizzati da ogni ESP32, disponibile mentre le schede sono ONLINE sulla rete locale.

## Nuova funzione

In **Impostazioni → NEXUS / ESP32 → Configura Wi-Fi → Leggi profili ESP sulla rete locale**, l'app interroga separatamente ESP-CUCINA ed ESP-MOBILE con il protocollo NXL2 autenticato. Vengono restituiti **solo i nomi delle reti (SSID)**, nell'ordine dei dieci profili in memoria, e un'indicazione su quale è attiva. Le password non vengono inviate. La richiesta non interrompe la regia e non richiede l'attivazione dell'AP. Con un firmware precedente appare un messaggio di timeout che invita ad aggiornare.

L'access point **NEXUS-esp-...** continua ad attivarsi solo in modalità configurazione: non è una rete che deve essere visibile quando l'ESP è già collegato al router. Il comando esistente per aggiungere/aggiornare reti rimane disponibile in modalità AP. Il firmware **non consente ancora di cancellare un singolo profilo**: non viene simulata tale funzione.

## Aggiornamento di entrambi gli ESP32 da Windows 11

1. Conserva una copia privata del tuo `abbinamento.json` originale sul PC. Il file **non è nello ZIP** e non va condiviso. Deve coincidere con le credenziali già presenti nei due ESP.
2. Estrai l'archivio. Da PowerShell nella cartella estratta esegui:

   `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\INSTALLA-E-AGGIORNA-ESP.ps1`

3. Lo script installa prima la GUI se la build WPF e i test sono riusciti; quindi seleziona il tuo file di abbinamento nell'apposita finestra. Lo script crea gli header delle chiavi solo in locale e compila con PlatformIO i firmware per ESP-CUCINA ed ESP-MOBILE.
4. Quando richiesto, indica la porta COM di ciascun ESP e conferma digitando **SI**. Puoi premere INVIO per compilare soltanto.
5. Non usare **Erase Flash**, non cambiare tabella delle partizioni, non rigenerare chiavi. Scollega i carichi elettrici e verifica i GPIO prima di caricare. Le impostazioni Wi-Fi sono conservate in NVS finché non viene cancellata/ripartizionata la flash. Fai comunque un backup prima di aggiornare.
6. La nuova versione WPF viene installata automaticamente dallo script unico prima di aggiornare gli ESP; se la build WPF fallisce, lo script non carica nessun firmware.

Il caricamento viene eseguito **sul tuo PC, non in questa chat**. Nessun aggiornamento fisico è stato svolto qui.

## Integrità e compatibilità

- Protocollo originale NXL2 invariato per regia, luci, fumo, mobile e OTA; aggiunto solo opcode 20 di lettura SSID autenticata.
- ESP-CUCINA: CH1–6 luci, CH7 fumo, CH8 extra. ESP-MOBILE: GPIO23 gruppo mobile, GPIO22 extra. Nessun GPIO modificato.
- Marcatori firmware aggiornati a `NEXUS/FW/cucina/v7` e `NEXUS/FW/mobile/v8`.
- Il firmware deve essere compilato **con le chiavi dell'abbinamento originale**: il generatore degli header nel progetto crea nuovi valori solo se il file privato è assente, ma lo script d'aggiornamento blocca la compilazione quando manca il file.
- Non sono stati ridotti limiti di failsafe, strobo a relè o durata fumo.
- Il progetto include test C++ sul buffer dell'elenco SSID, sulla capacità 10, sull'indice della rete attiva e sull'assenza delle password; il contratto condiviso C#/C++ è verificato staticamente.

## Limiti di test

Non sono disponibili in questo ambiente i toolchain PlatformIO per ESP32 né il compilatore WPF Windows: la compilazione dei firmware e la build grafica verranno eseguite su Windows. **Non considerare il firmware collaudato sui dispositivi prima di completare queste verifiche e il test fisico delle reti.**
