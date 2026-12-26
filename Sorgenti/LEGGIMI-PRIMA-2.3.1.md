# PulseLight + NEXUS 2.3.1 RC1 — regia digitale / tasti unificati / standby ESP

## Quale base?
Derivato dalla versione **2.3.0 RC1 con correzione compilazione UniformGrid**. Nessuna modifica firmware ESP32 rispetto alla base. Versione .NET: `2.3.1-rc1`.

## Nuova area nella barra laterale
- 06 ESP Console; 07 ESP Luci; **08 ESP Effetti** (schede cliccabili, con gruppi classici NEXUS invece del menu testuale); **09 Tasti DMX + ESP** (un solo registro di assegnazione); 10 Fumo; 11 Extra; **12 Regia / Audio digitale**.
- Gli indirizzi, il pairing e le polarità rimangono in **Impostazioni**, non nella console degli effetti.

## Due modalità di regia, un solo orologio principale
1. **Timeline completa** se Pulse Music fornisce un brano valido, già scaricato, analizzato e con timecode utilizzabile. Resta la modalità migliore per drop anticipati, strobo DMX e regia precomposta.
2. **Fallback WASAPI** automatico se la timeline non è utilizzabile e c'è audio attivo nell'uscita Windows. Non scarica il brano. Seleziona un'uscita audio in `12 Regia / Audio digitale`. In **Solo ESP** anima CUCINA/MOBILE e mantiene lo sfondo DMX; in **ESP + DMX** anima anche PAR e teste con transizioni di colore/intensità e movimenti lenti e limitati dalle calibrazioni.
3. Se non c'è audio, usa il fondo DMX più i canali luci ESP abilitati (scene con `NexusKitchen` / `NexusMobile`, altrimenti pattern di riposo). BLACKOUT e disarmo hardware prevalgono su tutto.
4. Quando torna il clock della timeline valida, la regia precomposta recupera la priorità. Non esiste un secondo player Pulse Music.

**Attenzione:** WASAPI cattura il mix dell'intera uscita audio Windows scelta, incluse notifiche e altri programmi. Senza audio attivo non vengono consegnati campioni. Se l'uscita è in modalità esclusiva o il driver non permette il loopback, selezionane un'altra. Il fallback non può conoscere i drop futuri come l'analisi offline. La prima compilazione richiede la disponibilità del pacchetto NuGet NAudio 2.2.1.

## Tastiera unica
In `09 Tasti · DMX + ESP` puoi assegnare A-Z e 0-9 a effetti e luci, `FLASH` (solo ESP), `DMX_FLASH` (solo DMX) o `DUAL_FLASH` (DMX + ESP sul medesimo tasto). L'associazione sostituisce la precedente mappatura **solo dopo conferma**, evitando la sovrapposizione di due registri. La pressione manuale prevale temporaneamente sulla regia anche quando AUTO è in corso; rilasciando il tasto torna il controllo automatico. Il comando DMX verifica sessione di strobo armata, preferenze, destinatari compatibili e master. **Il tasto non aggira le protezioni hardware degli ESP.**

## Relè, fumo, extra e luci
- Gli effetti ESP e l'analisi digitale emettono SOLO CH1–6 di ESP-CUCINA e CH1 di ESP-MOBILE. CH7 = fumo e CH8 = uscita extra, sempre separati.
- Le velocità software non rappresentano tempi di risposta garantiti sui relè reali. Il firmware impone sempre i propri limiti. Non accelerare relè meccanici oltre la frequenza e il ciclo di lavoro consentiti dal produttore.
- Per strobo intenso e rapido sono necessari dispositivi e uscite elettroniche adatti; evitare flash molto intensi o rapidi in presenza di persone sensibili alla luce intermittente.
- Le teste DMX in fallback ricevono solo movimenti graduali, soggetti a consenso Movimento e limiti pan/tilt già impostati. Lo strobo DMX usa i parametri dello shutter già calibrati, non imposta valori sconosciuti.

## Installazione su Windows 11
1. Conserva la versione funzionante 2.3.0 come backup. Estrai questo ZIP in una NUOVA cartella.
2. Mantieni sul PC il tuo originale `abbinamento.json`; non è incluso nel pacchetto. Non cancellare configurazioni o certificati.
3. Avvia `AVVIA-INSTALLAZIONE.cmd` con .NET 10 SDK e FFmpeg già configurati. Serve accesso a NuGet per NAudio, se non già nella cache.
4. Apri **12 Regia / Audio digitale**, seleziona l'uscita reale di riproduzione, abilita fallback automatico e seleziona Solo ESP o ESP + DMX. Fai partire una canzone non scaricabile e verifica movimento di meter e stato WASAPI.
5. Test iniziali: fixture non collegate e macchine del fumo scollegate; prova BLACKOUT, uscita audio silenziata, cambi di brano/seek, perdita rete e ripartenza; solo dopo verifica le uscite con carichi compatibili.
6. In **09 Tasti**, mappa per esempio `Q` a `DUAL_FLASH`; armo ESP e strobo DMX devono essere attivi. Prova tasto premuto, rilasciato, durante AUTO, durante fallback, dopo disarmo e BLACKOUT.
7. In **02 Regia musicale**, verifica che la timeline abbia precedenza quando la traccia è pronta; in attesa controlla che luci ESP partecipino al fondo senza azionare CH7 e CH8.

## Verifiche svolte / limiti
- PASS: 45 contratti statici versione 2.3.1; 1.024 combinazioni simulate di maschere CH7/CH8/mobile CH2.
- PASS: 67 contratti NEXUS 2.3.0; 78 di NEXUS 2.2.8; 26 di 2.2.7+; test aggiuntivi di Wi-Fi, device settings, UI pairing e math stage/sequence.
- `NexusIntegrationTests` include ora un test C# con 600 frame digitali sintetici, isolamento dei canali, dimmer/ruoli e scorciatoie combinate, **ma il test C# deve ancora essere eseguito su Windows**.
- **NON testati qui**: compilazione .NET 10/WPF, cattura WASAPI fisica, timing hardware DMX/ESP32 e smoke test grafico su Windows. Alcuni test di analisi musicale completi non sono stati completati in questo ambiente.
- Il progetto resta una release candidate, non un collaudo definitivo dell'impianto reale.
