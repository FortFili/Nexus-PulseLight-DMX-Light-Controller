# PULSE / NEXUS Studio — ESP32 Configuration Restore (RC di verifica)

**Origine:** PulseLight + NEXUS 2.2.0 RC2 FIX UI ABBINAMENTO; le impostazioni del dispositivo sono state confrontate con i sorgenti NEXUS 3.8.0. **Questa release NON è stata collaudata su Windows 11 né su ESP32 fisici**. Conservare una copia funzionante della release precedente fino al collaudo.

## Funzioni di NEXUS recuperate nel programma WPF unificato

Impostazioni > NEXUS / ESP32:

1. **Rete e abbinamento**: carica il file originale, cerca nelle cartelle comuni, IP manuali e tentativo di rilevamento mDNS (`esp-cucina.local`, `esp-mobile.local`). La verifica ONLINE continua a dipendere da un pacchetto ESP autenticato, non da un semplice ping.
2. **Configura reti Wi-Fi**: scelta ESP-CUCINA / ESP-MOBILE, visualizzazione della password dell'access point solo su richiesta, apertura impostazioni Wi-Fi di Windows, scansione delle reti dal SoftAP della scheda e invio cifrato di SSID/password. Non usa Bluetooth. Il firmware conserva fino a 10 profili e riavvia la scheda dopo la connessione riuscita.
3. **Parametri e microfono**: lettura della telemetria originale, polarità dei relè, configurazione del gruppo mobile, tipo microfono, gap di commutazione, lease watchdog, durata massima e pausa del fumo CH7, calibrazione ambiente. Scrittura solo a scheda disarmata; conferma addizionale se si inverte la polarità o si allentano i limiti del fumo.
4. **Firmware/OTA**: richiesta ESP autenticata per entrare nella modalità configurazione Wi-Fi o avviare ArduinoOTA. Richiede esplicita conferma, disarmo, firmware binario marcato per il ruolo corretto e compilato con le chiavi originali. Se questa verifica fallisce, l'upload viene rifiutato. OTA non si avvia automaticamente.
5. **Luci, regia, CH7 fumo, CH8 e sicurezza**: pagine precedenti conservate. CH7 NON fa parte delle maschere luci; CH8 resta uscita indipendente. Lo strobo DMX non viene trasferito sui contatti meccanici ESP.

## Cosa non è possibile senza cambiare il firmware

- **Elenco completo delle reti già salvate** e rimozione di un singolo SSID: l'interfaccia HTTP attuale espone la scansione delle reti visibili, ma non l'inventario dei profili già memorizzati. Non vengono mostrate password memorizzate.
- Il mDNS dipende dai servizi di risoluzione della rete e di Windows; se non funziona, mantenere gli IP manuali.
- L'ingresso microfono ESP si può impostare e calibrare: l'acquisizione continua di tale microfono nell'unica regia PulseLight richiede un ulteriore collegamento al flusso audio e non è stata aggiunta in questa correzione.

## Compatibilità, sicurezza e collaudo

- Protocolli verificati nei sorgenti: `NXL2` UDP con HMAC-SHA256; SoftAP `http://192.168.4.1` con AES-256-GCM (`NXP1`); OTA Arduino autenticato con challenge. I valori vengono confrontati con firmware incluso nello ZIP.
- Nessun `abbinamento.json` privato è inserito nel pacchetto. Il programma legge le chiavi dal file originale scelto sul PC. Non importare un file nuovo con chiavi diverse.
- Non ricaricare gli ESP32 per questa modifica: firmware invariati.
- Il test `Analysis/test_nexus_device_settings.py` controlla la corrispondenza del contratto tra interfaccia e firmware, **non** prova l'API sulla rete o la compilazione WPF.
- Lo script `COMPILA-E-INSTALLA-UNIFICATO.ps1` mantiene `dotnet build`, test .NET e smoke UI bloccanti prima dell'installazione. Test UI ampliato per aprire anche le nuove pagine (senza collegamento hardware).
- Per operazioni sul cablaggio: scollegare i carichi, usare solo i contatti CH7 del telecomando del fumo e verificare la documentazione della macchina. L'OTA deve avvenire con alimentazione affidabile.

## Comandi Windows 11

Estrarre la cartella, quindi da PowerShell:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\COMPILA-E-INSTALLA-UNIFICATO.ps1
```

Per verificare soltanto la compilazione senza installare:

```powershell
dotnet build .\PulseLight\PulseLight.csproj -c Release
```

Se la compilazione o lo smoke falliscono, NON sostituire la release precedente. Inviare solo gli errori o il log `UI-SMOKE.log`, eliminando eventuali credenziali inserite manualmente.
