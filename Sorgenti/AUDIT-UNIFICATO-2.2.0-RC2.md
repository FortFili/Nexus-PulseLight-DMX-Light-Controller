# PULSE / NEXUS STUDIO 2.2.0 RC2 — Audit tecnico e limiti di verifica

**Base:** ultimo archivio FIX5 della 2.1.0 RC1 ricevuto nella conversazione. Questo aggiornamento riguarda organizzazione UI, navigazione, edit del palco e regressioni di serializzazione. **Non è una build Windows certificata**: il runtime della sessione non dispone di .NET 10/WPF né di dispositivi reali.

## Modifiche realmente inserite

1. **Navigazione:** cinque voci operative (Palco/Live, Regia, Coda/Analisi, FX, Scene). Configurazione in finestra indipendente; funzioni avanzate preservate.
2. **Configurazione:** sottopagine autonome per patch, calibrazione, gruppi, moduli, scorciatoie DMX; rete, luci, fumo CH7 e sicurezza NEXUS; Pulse Music; regia; diagnostica. Le pagine esistenti sono trasferite una volta, senza assegnare lo stesso controllo WPF a più genitori.
3. **Palco fisico:** posizionamento di fixture DMX e oggetti NEXUS senza ridisegnare e distruggere il visual durante il trascinamento. Scelta DMX apre l'inspector. In modalità Modifica palco, Shift+rotella ruota di 15°; l'inspector accetta gradi esatti e incrementi, con ripristino a zero.
4. **Persistenza:** proprietà `StageRotationDeg` delle fixture DMX e `RotationDeg` delle posizioni NEXUS serializzate nel file show. I vecchi show che non le hanno mantengono orientamento 0°. Validazione degli angoli nel range 0–359°. La rotazione grafica non cambia il pan/tilt DMX né un pin ESP.
5. **Sessione:** le opzioni avanzate di armo DMX sono in un pannello richiudibile. Il blackout e i comandi operativi non vengono eliminati.
6. **Installer:** compilazione WPF prima dei test; publish self-contained; smoke test WPF `--smoke-ui` (apertura palco e sei sezioni delle impostazioni, chiusura e riapertura, nessun armamento) prima di installare; rollback se lo spostamento della cartella installata non va a buon fine.

## Controlli effettivamente svolti in questo ambiente

- Enumerati **95 file `.cs`**, **6 progetti `.csproj`**, **10 sorgenti Python in `Analysis/`**, tutti attraversati da controlli statici (delimitatori C#, XML/XAML, AST Python); **zero anomalie nei controlli statici**. Questa verifica **non sostituisce Roslyn**.
- Riletta la catena operativa: `PlayerConnection.cs` → `MusicDesk.cs` / `TrackPlan` → `ConcertScore.cs` / `ConcertPlayback.cs` → `LivePlayback.cs` / `LiveLayers.cs` → `NexusIntegratedDesk.cs` / `NexusCuePlan` → `NexusLink.cs`.
- Le **94 unità sorgente firmware, analizzatore e Core protette** sono identiche byte per byte alla base FIX5, fatta eccezione per `Core/Model.cs`, modificato esclusivamente per la proprietà della rotazione e la sua validazione.
- Python reale: PASS `test_analyze.py`, `test_drops.py`, `test_sequence_math.py`, `test_theme_math.py`, `test_drive_math.py`.
- Python reale: `test_stage_math.py` **NON SUPERATO**, per una verifica di testo che richiede la stringa `RigGroups.Phase(f)` in `Core/StageComposition.cs`. Nel sorgente protetto, già uguale alla base FIX5, viene invece usato `RigGroups.Bank(f)` e il file descrive esplicitamente la scelta dei gruppi fisici A/B/C. Il test statico è rimasto invariato: serve una revisione indipendente del contratto prima di correggere test o implementazione.
- `test_drop_scenarios.py` e altre suite potenzialmente lunghe non completate nel collaudo di questa sessione. I test C# non sono stati eseguiti qui.
- **Impossibile certificare** avvio WPF, test grafico, DMX fisico, connessione ESP o accuratezza su canzoni reali da Linux. Il nuovo smoke test fa parte dello script Windows e bloccherà l'installazione in caso di fallimento.

## Analisi delle parti della regia

| Livello | File verificati | Responsabilità / stato |
|---|---|---|
| Player e clock | `PulseLight/PlayerConnection.cs`, `PulseLight/MusicDesk.cs` | API v1, timecode, coda e preparazione. Nessuna seconda regia. |
| PCM e analisi | `Analysis/analyze.py`, `Core/MusicAnalysis.cs`, `Core/TrackPlan.cs`, `Core/ConcertScore.cs`, `Core/OfflineMusicMap.cs` | Estrazione beat, sezioni, cache e drop. Logica invariata. |
| Composizione | `Core/StudioScore.cs`, `Core/StudioCompositionPlanner.cs`, `Core/ConcertPlayback.cs`, `Core/StageComposition.cs`, `Core/EditorialScore.cs`, `Core/MusicDirector.cs`, `Core/MusicDrive.cs`, `Core/PhraseDirector.cs` | Produzione e riproduzione partitura DMX; moduli invariati. |
| Strati live | `PulseLight/LivePlayback.cs`, `PulseLight/LiveLayers.cs`, `PulseLight/PerformanceDesk.cs`, `PulseLight/StrobeDesk.cs` | Cue DMX, accenti, strobo e stop; moduli invariati. |
| Traccia ESP | `Core/NexusCuePlan.cs` (oppure file che definisce la classe), `PulseLight/NexusIntegratedDesk.cs`, `PulseLight/NexusTrackDesk.cs`, `PulseLight/ScoreStrip.cs` | Unica timeline per CH1–6 cucina e CH1 mobile. NEXUS isolato dal DMX. |
| Trasporto | `PulseLight/NexusLink.cs`, `PulseLight/DmxOutput.cs`, `PulseLight/HardwareController.cs` | Auth UDP, armo esplicito, watchdog, TX DMX. Codice invariato. |
| Sicurezza NEXUS | `PulseLight/NexusSettingsDesk.cs`, `PulseLight/NexusIntegratedDesk.cs` | CH7 fumo solo con consenso e trigger, CH8 extra escluso dalla regia. Nessuna modifica alle protezioni fisiche. |
| UI e salvataggio | `PulseLight/StageController.cs`, `PulseLight/NexusStageDesk.cs`, `PulseLight/StageRotationDesk.cs`, `PulseLight/SystemSettingsDesk.cs`, `Core/Model.cs`, `PulseLight/ShowPersistence.cs` | Le modifiche RC2 riguardano selezione, trascinamento, rotazione e navigazione, non frame hardware. |

## Matrice di collaudo obbligatoria sul PC Windows

1. Da terminale eseguire il solo script `COMPILA-E-INSTALLA-UNIFICATO.ps1`. Se `dotnet build` o `NexusIntegrationTests` falliscono, NON installare.
2. Lo smoke test `PulseLight.exe --smoke-ui` viene eseguito automaticamente dall'installer prima della copia. Controllare `BUILD/PulseLight-NEXUS/UI-SMOKE.log`; deve contenere `OK`.
3. Eseguire il programma con output DMX e ESP scollegati, selezionare e spostare sette DMX e cinque elementi NEXUS, ruotarli e riavviare; verificare persistenza dello show.
4. Aprire/chiudere ripetutamente ogni sottopagina impostazioni, senza crash né duplicazione dei controlli.
5. Collegare un solo sistema alla volta senza carichi, verificare armo/disarmo e blackout; poi collaudare DMX+ESP con protocolli e alimentazioni separati.
6. Preparare un brano scaricato, provare pausa, seek, cambio brano, drop, recupero connessione; controllare la corrispondenza delle maschere NEXUS e l'uscita reale.
7. Solo dopo verifiche del contatto remoto CH7 e dell'area, provare macchina del fumo con un operatore presente. CH8 non deve partecipare alla regia; strobo DMX non deve diventare strobo meccanico sui relè.

## Limiti aperti

- La RC2 **non include** un nuovo algoritmo di previsione, un nuovo motore musica o un firmware ESP modificato: mantenuti quelli della base per evitare regressioni mentre si rifinisce l'interfaccia.
- Non è stata compiuta una prova di stabilità sullo show fisico né verificata l'interoperabilità con la versione Pulse Music installata dall'utente.
- Non si può dichiarare “perfetto” o “definitivo” finché non passano compilazione Windows, smoke UI, test della regia e collaudo hardware.
