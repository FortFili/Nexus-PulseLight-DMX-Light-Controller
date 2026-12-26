# PulseLight + NEXUS 2.3.5 RC1 — regia digitale e diagnostica ESP-CUCINA

Base: 2.3.4 FIX STABILITA ESP NXL2. Questa versione **non modifica il firmware** e non aggira le protezioni dei relè.

## Regia digitale live (WASAPI)
- Analisi mono a tre bande (gravi, medi, alte), variazioni di energia, eventi kick/snare/hat, beat e confidenza.
- Sei profili selezionabili: Festival, Techno, Melodico, Minimal, Atmosfera e NEXUS classico; regolazione dinamica 0,5–1,6x persistente.
- PAR: ruoli diversi per protagonista/risposta/accompagnamento, colori e livelli autonomi. Teste mobili: traiettorie sfalsate, limiti pan/tilt e permesso fisico di movimento rispettati.
- ESP: pattern separati secondo lo stile selezionato, timing indipendente cucina/mobile. CH7 fumo, CH8 extra e Mobile CH2 esclusi dagli effetti musicali.
- Silenzio reale o assenza di campioni freschi = nessun effetto di uscita. Nessun secondo player o clock musicale.

## ESP-CUCINA: diagnosi alimentazione relè
Se la scheda torna online scollegando il modulo a 8 relè, verificare PRIMA l'alimentazione e i collegamenti elettrici; non aumentare il failsafe per mascherare i riavvii.
1. Spegnere tutto, scollegare i carichi dei relè e l'interfaccia remota del fumo. Non intervenire su tensione di rete.
2. Alimentare ESP32 con USB stabile; usare per i relè un alimentatore **della tensione nominale del modulo** con corrente sufficiente (tipicamente 5 V 2 A per modulo 5 V, da verificare su modello specifico). Non alimentare le bobine dal pin 3V3 o da un GPIO dell'ESP.
3. VCC, JD-VCC e GND dipendono dal modello: con optoisolamento reale può essere necessario separare completamente le masse; senza isolamento comune spesso serve GND comune. NON collegare le linee senza prima identificare il modulo.
4. Testare la connessione dell'ESP con l'alimentazione del modulo relè attiva, ma con IN1–IN8 temporaneamente scollegati. Collegare un ingresso alla volta solo dopo aver verificato compatibilità logica 3,3 V e polarity active-low.
5. Da USB seriale a 115200 baud cercare 'Brownout detector was triggered' o sequenze di riavvio. Misurare alimentazione in bassa tensione sotto carico (picchi rapidi possono sfuggire al multimetro).
6. Non disabilitare il brownout detector e non bypassare il failsafe. Mantenere macchina del fumo fisicamente scollegata durante la diagnostica.

## Verifiche svolte nel sistema di preparazione
- PASS test statici Python: integrazione 2.3.5, regia digitale 2.3.1/2.3.2/2.3.3, NEXUS 2.3.4, UI, Wi-Fi e protocollo.
- PASS test nativi C++ protezioni fumo/relè, profili Wi-Fi e 200 scenari deterministici di isolamento CH7/CH8.
- NON ESEGUITI qui: compilazione .NET 10/WPF, regressioni C# e test dei dispositivi reali (WASAPI, DMX, ESP32, alimentatori e relè).

**La 2.3.5 NON corregge elettricamente l'alimentatore dei relè**. Per risolvere disconnessioni fisiche serve il cablaggio/alimentazione adeguato al modulo reale.
