# AUDIT — PULSE / NEXUS 2.1.0 RC1

## Origini
- Originale PulseLight 1.9.0 GROUPS PAR RIBBON, base regia C# WPF.
- Originale NEXUS 3.8.0 Windows, base ESP32, trasporto locale NXL2 e firmware invariato.
- Punto di partenza del refactor: archivio unificato 2.0.1 con la correzione `System.IO.Path`.

## Difetti identificati nella 2.0.1
1. NEXUS disegnato con coordinate **fisse** `w/2`, `h - 103`, ecc.; non era parte della logica di drag & drop della Canvas DMX.
2. Layout NEXUS non incluso nello show; dopo riavvio nessun posizionamento personalizzato.
3. Clic su un cassone effettuava una commutazione manuale inattesa, invece di selezionare un oggetto.
4. Un singolo lungo pannello NEXUS nel lato destro mescolava IP, abbinamento, relè, fumo, interlock ed extra.
5. La schermata LIVE riservava spazio a una grossa fila di fixture DMX; lo spazio palco era ridotto.
6. La timeline mostrava soltanto una corsia semplificata NEXUS e non distingueva mobile e candidato fumo.
7. Splash con tempo artificiale di ~2,2 secondi prima di costruire la finestra principale.
8. Gli spostamenti di fixture DMX non erano salvati automaticamente al rilascio, a differenza dei nuovi ESP.

## Modifiche concrete ai sorgenti
- `Core/Model.cs`: modello separato `NexusStagePoint`/`NexusStageLayout`, coordinate per C1-C3/M/F, etichette, opt-out per regia, validazione e filtro maschera CH1–6, CH1 mobile. JSON retrocompatibile.
- `PulseLight/NexusStageDesk.cs`: 5 oggetti palco reali, selezione, drag & drop con mouse capture e limiti normalizzati, inspector contestuale, controlli manuali solo espliciti, anteprima da telemetria ESP.
- `PulseLight/StageController.cs`: stesso flusso di selezione, trascinamento e salvataggio di DMX e NEXUS; il movimentato NEXUS aggiorna solo Canvas.Left/Top durante il drag, evitando ricostruzioni superflue.
- `PulseLight/SystemSettingsDesk.cs`: finestra dedicata di configurazione, categoria PulseLight / DMX, categoria NEXUS / ESP32, Pulse Music, regia, diagnostica.
- `PulseLight/NexusSettingsDesk.cs`: quattro schede NEXUS distinte (rete, luci/regia, fumo, sicurezza/extra), nomi personalizzabili CH8 e mobile CH2, consenso fumo session-only.
- `PulseLight/NexusTrackDesk.cs`: editor per frasi e velocità conservato, separato dal trasporto e dalla GUI palco.
- `PulseLight/NexusIntegratedDesk.cs`: unico collegamento NXL2, con filtro per oggetti soltanto durante la regia (mai sui comandi manuali).
- `PulseLight/WorkspaceNavigation.cs`, `ConsoleWindow.cs`: sidebar semplificata, impostazioni esterne, panoramica DMX richiudibile, inspector contestuale, area palco più ampia.
- `PulseLight/ScoreStrip.cs`: corsie separate per sei luci, mobile e marker drop CH7 nella stessa timeline PulseLight.
- `PulseLight/Splash.cs`: testo con gradiente WPF e apertura al termine della costruzione, senza timer fittizio di caricamento.
- `NexusIntegrationTests/Program.cs`: test di salvataggio JSON, migrazione vecchio show, esclusione dei canali e coordinate invalide.
- `QA/verify_unified21.py`: verifica statica non sostitutiva di una compilazione WPF.

## Invarianti hardware e rischi
- Solo PulseLight genera le partiture. NEXUS applica le maschere limitate ai canali luce previsti e il cue fumo è un'azione separata.
- CH7 **fumo**, CH8 **extra**, ESP-MOBILE CH1 quattro lampade, CH2 extra. Firmware ESP invariato; non si cambiano pairing, GPIO, relè.
- L'anteprima usa gli stati ESP confermati; non è garanzia che il relè abbia fisicamente commutato.
- Nessun aggiramento delle protezioni del firmware per inseguimenti/strobo rapidi. Non alimentare il fumogeno tramite CH7.
- Testare in sicurezza con carichi scollegati, poi con hardware controllato. Predisporre protezioni elettriche adeguate.

## Verifiche condotte qui
- 284 controlli statici eseguiti sui file C#, XML e sui riferimenti incrociati: PASS.
- Le suite Python musicali non hanno terminato entro il timeout locale: nessuna attestazione di pass.
- SDK Windows WPF .NET 10 non presente in questo ambiente; compilazione WPF, GUI e dispositivo DMX/ESP **NON eseguiti**.
- Lo script Windows esegue tutte le suite .NET (inclusi i nuovi test show), la compilazione WPF e la pubblicazione, interrompendo in caso di errore.

## Checklist di collaudo Windows prima dell'uso live
1. Eseguire `COMPILA-E-INSTALLA-UNIFICATO.ps1 -SoloCompila`; vedere NexusIntegrationTests, Tests, ChoreoTests, StudioTests e WPF build tutti PASS.
2. Aprire la GUI e verificare nessuna eccezione.
3. Trascinare DMX, C1, C2, C3, M e F; chiudere/ripartire e verificare posizioni e nomi salvati.
4. Aprire/chiudere **Impostazioni** almeno due volte; verificare categorie DMX/NEXUS/Regia/Pulse Music.
5. Verificare che un semplice clic su oggetto NEXUS NON azioni fisicamente il relè; usare il controllo manuale esplicito solo in situazione sicura.
6. Prova blackout, interruzione rete, pausa, seek, fine brano, cambio traccia, perdita timecode.
7. Verificare CH8 sempre escluso dall'auto, fumo CH7 solo con consenso e protezioni firmware.
8. Test con DMX e i due ESP contemporaneamente, controllando misure di latenza, jitter e recupero dopo errori.

## Mancanti che non vanno chiamati "implementati"
- Setup nativo Wi-Fi da C# e OTA firmato gestito dalla nuova app.
- Collaudo full end-to-end con hardware reali e Pulse Music attivo.
- Garanzia di perfetta sincronizzazione su ogni traccia musicale: richiede misure e test su brani reali.
- Certificazione di release production-ready: **non dimostrata**.
