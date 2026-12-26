# Architettura tecnica

Pulse Music -> PulseClient (PulseLight/Core/Model.cs) -> TrackPlan -> ConcertScore -> ConcertPlayback/Performances -> RenderLiveTick (DMX) + NexusCuePlan (relay track) -> NexusLink (UDP/NXL2 autenticato) -> ESP-CUCINA/MOBILE.

Unico ciclo UI `PulseLight/LivePlayback.cs`, 50 ms, con timeout/blackout indipendenti. Interfaccia unica: `PulseLight/StageController.cs`, `PulseLight/ScoreStrip.cs`, `PulseLight/MusicDesk.cs`; pagina settings propria: `PulseLight/NexusIntegratedDesk.cs`. Le scene condivise hanno due maschere NEXUS opzionali, retrocompatibili.

Nessun token Pulse Music, chiave ESP o Wi-Fi e incluso negli artefatti. La sessione fisica richiede azione dell'operatore.

Per le richieste originali e la cronologia del progetto: NEXUS 3.8.0 (preservato come sorgenti in `NEXUS-RIFERIMENTO`), PulseLight 1.9.0 come unica UI principale.
