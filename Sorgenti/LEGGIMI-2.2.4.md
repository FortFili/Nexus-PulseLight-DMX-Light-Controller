# PulseLight + NEXUS 2.2.4 RC1 — stabilità ESP, effetti più veloci, drop con molto strobo

Base: 2.2.3 RC1. Firmware ESP **invariato**. Installazione come sempre: `COMPILA-E-INSTALLA-UNIFICATO.ps1`.

## 1. ESP a volte online, a volte offline (NexusLink.cs)
Cause trovate nel codice:
- ping e ricerca dell'ESP erano legati al timer dell'interfaccia: se si fermava >0,85 s l'ESP smetteva di ricevere ping e veniva dato offline;
- bastavano ~1,7 s senza stato per azzerare la sessione, ma l'ESP ignora una sessione nuova finché non scade la vecchia → riaggancio lento e stato che oscilla.
Ora:
- il keepalive gira sempre; con l'interfaccia ferma le uscite vanno a zero e l'Off è ripetuto finché l'ESP lo conferma;
- silenzio breve (>0,45 s): riprova sulla stessa sessione e mostra "Ricollegamento in corso…" (non OFFLINE); reset completo solo dopo ~4 s;
- ESP riavviato (nuova epoca): riaggancio rapido.
Diagnosi dal codice: da verificare con le schede reali.

## 2. Effetti lenti
- Nuovo moltiplicatore **Velocità effetti luce** (Impostazioni → Transizioni), default 200% (+25% nei drop). 100% = comportamento 2.2.3.
- Regia live: dissolvenze più rapide; effetti live (preset) a 2×.
- Dopo la modifica serve "ricomponi" sul brano.

## 3. Strobo
- Drop: burst su tutto il drop agganciati ai beat, max 1 s, pausa minima 0,16 s (prima 0,45 s). Nel test sintetico copre ~82% del drop.
- Energia molto alta: tutti i banchi insieme.
- Rampa: un lampo a ogni beat negli ultimi 8 beat della costruzione prima del drop (interruttore nel pannello Strobo).
- CH5 nei drop: nuovo slider (default 190); la rampa usa una velocità intermedia. Il valore "calibrato" resta per gli altri accenti.
- Armo/consenso della sessione strobo invariati. Cambiare il CH5 richiede la riconferma come prima.
- I relè NEXUS NON fanno strobo rapido (resta il vincolo meccanico).
- Attenzione a persone fotosensibili.

## Verifiche
Suite C# Tests (673), ChoreoTests (86), StudioTests e i controlli Python statici: PASS su Linux.
I file WPF modificati (NexusLink, StrobeDesk, PerformanceDesk, LiveLayers, ShowDesk) NON sono stati compilati qui: lo fa lo script di installazione su Windows (si ferma se c'è un errore). Collaudo su hardware: da fare.
