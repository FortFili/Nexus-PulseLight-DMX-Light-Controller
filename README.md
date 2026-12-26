# ⚡ NEXUS Pulse

![Platform](https://img.shields.io/badge/Platform-Windows-0078D6?style=for-the-badge&logo=windows)
![ESP32](https://img.shields.io/badge/ESP32-E7352C?style=for-the-badge&logo=espressif)
![ESP8266](https://img.shields.io/badge/ESP8266-555555?style=for-the-badge)
![DMX](https://img.shields.io/badge/DMX512-8A2BE2?style=for-the-badge)
![Status](https://img.shields.io/badge/Status-In_Development-orange?style=for-the-badge)

> **Music. Lights. One Control System.**

NEXUS Pulse è una piattaforma avanzata di controllo e automazione luminosa progettata per sincronizzare luminarie, dispositivi Wi-Fi e apparecchiature DMX con la musica in tempo reale.

Il progetto nasce con l'obiettivo di centralizzare la gestione di un intero impianto luminoso attraverso un'unica interfaccia, combinando automazione, controllo manuale, regia musicale e tecnologie IoT.

Grazie alla sua architettura modulare, NEXUS Pulse è progettato per adattarsi a installazioni domestiche, luminarie natalizie, eventi e spettacoli musicali.

---

## ✨ Funzionalità

### 🎛️ Controllo centralizzato
- Gestione indipendente dei canali luminosi.
- Controllo simultaneo di più dispositivi.
- Effetti dinamici e sequenze personalizzabili.
- Monitoraggio dello stato delle periferiche.
- Sistema di armo e disarmo della regia.

### 🎵 Regia musicale Pulse
- Sincronizzazione degli effetti con la musica.
- Analisi dinamica dell'andamento musicale.
- Gestione di beat, drop e transizioni.
- Effetti cromatici, flash e strobo.
- Illuminazione ambientale durante le pause.
- Integrazione con PulseMusic.

### 🌐 Connettività Wi-Fi
- Supporto ESP32 ed ESP8266.
- Gestione di controller distribuiti.
- Monitoraggio delle connessioni.
- Gestione delle riconnessioni automatiche.

### 💡 Controllo DMX512
- Supporto per interfacce USB-DMX compatibili.
- Gestione fari PAR RGB/RGBW.
- Controllo delle teste mobili.
- Regolazione PAN, TILT, colori e intensità.
- Sincronizzazione con gli effetti musicali.

---

## 🏗️ Architettura

```mermaid id="y35tfg"
flowchart TD
    A["NEXUS Pulse"] --> B["Regia Manuale"]
    A --> C["Pulse Engine"]
    A --> D["Regia Digitale"]
    E["PulseMusic"] --> D

    B --> F["Gestione Effetti"]
    C --> F
    D --> F

    F --> G["Wi-Fi"]
    F --> H["USB-DMX"]

    G --> I["ESP32 / ESP8266"]
    I --> J["Luminarie"]

    H --> K["Moving Heads"]
    H --> L["PAR RGBW"]

    M["Backend / VPS"] -.-> A
    M -.-> E
```

---

## 🖥️ Requisiti di sistema

| Componente | Configurazione consigliata |
|---|---|
| Sistema operativo | Windows 10 / 11 x64 |
| Processore | Quad-Core o superiore |
| RAM | 8 GB |
| Archiviazione | SSD |
| Connessione | Ethernet / Wi-Fi |
| Microcontrollori | ESP32 / ESP8266 |
| Illuminazione professionale | Interfaccia USB-DMX compatibile |

---

## 🚀 Installazione

### 1. Clonare la repository

Installare Git e aprire PowerShell.

```bash id="4bvjkg"
git clone https://github.com/FortFili/NEXUS-Pulse.git
cd NEXUS-Pulse
```

### 2. Installare le dipendenze

Installare gli strumenti richiesti dai componenti presenti nella repository:

- Ambiente di sviluppo del software principale.
- Arduino IDE o PlatformIO per i firmware ESP.
- Driver dell'interfaccia USB-DMX.
- Eventuali runtime e dipendenze del backend.

### 3. Avviare il software

Utilizzare l'eseguibile disponibile nella sezione [Releases](https://github.com/FortFili/NEXUS-Pulse/releases), se presente, oppure compilare il progetto dai sorgenti seguendo le istruzioni della relativa versione.

---

## ⚙️ Configurazione

### Dispositivi ESP

1. Caricare il firmware compatibile sul microcontrollore.
2. Configurare le credenziali della rete Wi-Fi.
3. Collegare il controller alla stessa rete della regia.
4. Associare il dispositivo a NEXUS Pulse.
5. Configurare e verificare i canali luminosi.

### Dispositivi DMX

1. Collegare l'interfaccia USB-DMX al computer.
2. Installare i driver necessari.
3. Configurare gli indirizzi DMX delle apparecchiature.
4. Associare le funzioni dei rispettivi canali.
5. Verificare colori, intensità e movimenti.

### PulseMusic

1. Avviare una versione compatibile di PulseMusic.
2. Configurare l'integrazione con NEXUS Pulse.
3. Selezionare la regia digitale.
4. Avviare un brano e verificare la sincronizzazione.

---

## 🎮 Modalità operative

| Modalità | Descrizione |
|---|---|
| **Manual** | Controllo diretto dell'impianto |
| **Pulse** | Regia automatica sincronizzata con la musica |
| **Digital** | Integrazione musicale con PulseMusic |
| **Ambient** | Illuminazione atmosferica e ambientale |

---

## 🔄 Aggiornamenti

Per aggiornare i sorgenti all'ultima versione disponibile:

```bash id="0x1vga"
git status
git pull --ff-only
```

Si consiglia di effettuare un backup delle configurazioni personali prima di ogni aggiornamento.

---

## 🛠️ Risoluzione dei problemi

| Problema | Possibile soluzione |
|---|---|
| ESP offline | Verificare rete Wi-Fi, alimentazione e indirizzo IP |
| DMX non riconosciuto | Controllare driver e collegamento USB |
| Effetti in ritardo | Verificare carico CPU e latenza di rete |
| Fari non sincronizzati | Controllare indirizzamento e mappatura DMX |
| Software non avviabile | Verificare runtime e dipendenze |
| PulseMusic non connesso | Verificare compatibilità e configurazione dei servizi |

---

## 🗺️ Roadmap

- [ ] Ottimizzazione del motore di sincronizzazione musicale.
- [ ] Miglioramento del riconoscimento di beat e drop.
- [ ] Riduzione della latenza Wi-Fi e DMX.
- [ ] Espansione della libreria degli effetti.
- [ ] Controllo remoto da smartphone.
- [ ] Integrazione avanzata con PulseMusic.
- [ ] Miglioramento dell'interfaccia grafica.
- [ ] Sistema di diagnostica centralizzato.
- [ ] Backup e ripristino delle configurazioni.
- [ ] Aggiornamenti automatici.

---

## ⚠️ Avvertenze

Il progetto è attualmente in fase di sviluppo attivo. Alcune funzionalità potrebbero essere sperimentali, incomplete o soggette a modifiche.

Utilizzare apparecchiature certificate, protezioni elettriche adeguate e sistemi di arresto di emergenza indipendenti dal software. Prestare particolare attenzione agli effetti stroboscopici e alle sorgenti luminose ad alta intensità.

Non pubblicare credenziali, chiavi API o configurazioni riservate nella repository.

---

## 🐛 Segnalazione problemi

Per segnalare malfunzionamenti o proporre nuove funzionalità, utilizzare la sezione [Issues](https://github.com/FortFili/NEXUS-Pulse/issues), indicando:

- Versione del software.
- Hardware utilizzato.
- Descrizione del problema.
- Procedura per riprodurlo.
- Eventuali log o screenshot privi di dati sensibili.

---

## 📄 Licenza

Copyright © 2026 FortFili. Tutti i diritti riservati, salvo diversa indicazione nella licenza del progetto.

Le dipendenze di terze parti mantengono le rispettive licenze.

---

<div align="center">

### ⚡ NEXUS Pulse

**Every beat becomes light.**

Developed by [FortFili](https://github.com/FortFili)

Music • Lighting • Automation • Technology

</div>
