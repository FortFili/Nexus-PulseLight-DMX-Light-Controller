# Audit tecnico — Aggiornamento Wi-Fi NEXUS

Base: PULSE/NEXUS 2.2.1 FIX RETI ESP; estensione 2.2.2 RC1.

## Difetto risolto

Il firmware precedente conservava fino a 10 `Credentials` in NVS (`wifilist`) ma non esportava l'elenco SSID tramite connessione LAN autenticata. La GUI mostrava soltanto reti visibili via AP e stato ONLINE/OFFLINE. L'AP di configurazione non deve restare attivo durante l'esecuzione dello show.

## Modifiche

- `NEXUS-FIRMWARE/firmware/common/wifi_profiles.hpp`: serializzazione compatta **solo degli SSID**; controllo limiti e posizione della rete attiva; mai password o contenuto NVS completo.
- `NEXUS-FIRMWARE/firmware/common/wire.hpp`: opcode NXL2 `WIFI_LIST=20`, versione pacchetto invariata per retrocompatibilità.
- `NEXUS-FIRMWARE/firmware/common/node.hpp`: risposta soltanto dopo controllo HMAC valido, epoch/session/proprietario; nessuna modifica a output, reti o contatori regia. Buffer UDP ampliato da 160 a 448 byte per contenere 10 SSID.
- `PulseLight/NexusLink.cs`: richiesta solo lettura con ritentativi, timeout, convalida lunghezze UTF-8 e corrispondenza sequenza.
- `PulseLight/NexusDeviceSettingsDesk.cs`: pannello reti salvate di entrambi gli ESP, segnalazione della rete attiva, distinzione dalle reti Wi-Fi disponibili via AP.
- `NEXUS-FIRMWARE/firmware/esp_cucina/esp_cucina.ino`, `esp_mobile.ino`: marker rispettivamente v7/v8, GPIO invariati.
- Ripristinata la tabella di partizioni **identica** alla base originale NEXUS 3.8.0, precedentemente omessa dagli ZIP unificati (nvs `0x9000`, `0x5000`, OTA app0/app1). Non cambiare partizionamento nei dispositivi già configurati.
- `AGGIORNA-SOLO-ESP.ps1`: script Windows con selezione del file di abbinamento originale, compilazione di entrambi i ruoli e upload USB solamente dopo conferma.

## Sicurezza e compatibilità

Lettura SSID consentita solo alla sessione NXL2 autenticata del proprietario. Le credenziali Wi-Fi **non** vengono inviate. Le password AP/OTA e le chiavi di abbinamento non sono presenti nel pacchetto. Il vecchio firmware ignora il nuovo opcode e l'app comunica un timeout informativo. Nessuna cancellazione flash. Le funzioni FOG/CH7, extra CH8, I2S, failsafe e ritmo DMX/NEXUS non sono modificate.

## Verifiche svolte nell'ambiente disponibile

- `g++ -std=c++17 .../tests/wifi_profiles.cpp`: PASS, inclusi 10 profili, rete attiva, limiti buffer e verifica che le password non entrino nel payload.
- `g++ -std=c++17 .../tests/safety.cpp`: PASS, uscite e protezioni originali.
- Python: `test_nexus_device_settings`, `test_nexus_wifi_visibility`, `test_nexus_firmware_wifi_list`, `test_wpf_nexus_editor_pairing`, `test_wpf_session_parent`, `test_stage_math`: PASS (questi sono controlli di codice e modelli, non prove di comunicazione fisica).
- Controlli Python su sequenze e temi: PASS; non usati per certificare hardware.
- **Non eseguita** compilazione PlatformIO ESP32, WPF Windows 11 o test LAN fisico: gli strumenti e i dispositivi necessari non sono disponibili nell'ambiente.

## Collaudo richiesto su Windows 11

1. Fare backup del file `abbinamento.json` originale. Non condividerlo o includerlo negli ZIP.
2. Compilare i due firmware con lo script, verificando `SUCCESS` per ciascuna scheda.
3. Verificare che i marker ruolo, il layout delle partizioni e le chiavi originali siano quelli corretti.
4. Caricare un ESP alla volta via USB senza erase e testare connessione e stato delle uscite in modalità disarmata.
5. Compilare e installare il nuovo WPF usando `COMPILA-E-INSTALLA-UNIFICATO.ps1`.
6. In Impostazioni NEXUS, verificare gli SSID e quello attivo per cucina e mobile e verificare che nessuna password sia visualizzata.
7. Solo a impianto scollegato dai carichi e dopo conferma rete, verificare le modalità manuale, regia, blackout, failsafe e fumo remoto CH7.
