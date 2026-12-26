# PulseLight + NEXUS 2.2.9 RC1 — ESP veloci (canale KEYS), strobo relè, fumo nella regia

Base: 2.2.8 RC1 + confronto con NEXUS 3.8.0. Firmware ESP **invariato** (nessun riflash necessario).

## Perché gli ESP erano lentissimi (causa trovata confrontando NEXUS e PulseLight)
- NEXUS 3.8 manda musica, strobo ed effetti sul comando **KEYS** dell'ESP. PulseLight usava **SET**.
- Nel firmware SET può riaccendere un relè solo dopo l'«intervallo minimo» configurato sulla scheda (di serie **1000 ms**), KEYS invece dopo **100 ms** (protezione contatti, immutata). Inoltre PulseLight pianificava ogni cue con almeno quell'intervallo → 1 cambio al secondo.
## Cosa è stato fatto
- `NexusLink`: i relè ricevono la maschera con **KEYS** (cucina 0xBF, mobile 0x03; CH7 fumo mai incluso). OFF, lease, armo e disarmo come prima.
- Pianificazione: nuovi **profili relè** come `relay_guard` di NEXUS — Prudente 450 ms, **Bilanciato 150 ms (default)**, Veloce 110 ms; gruppo mobile ×1,25. Impostazioni → NEXUS → Tempi effetti. Nel test sintetico: 77 cue invece di 12.
- **6 nuovi effetti**: StroboRele, StroboAlternato, StroboCoppie, Raffica, ScintillaRapida, DoppioRimbalzo (in AUTO sono usati per drop e costruzioni; disponibili anche nei tasti e negli effetti live).
- **Fumo (CH7)**: il motivo per cui non partiva ora è visibile (stato «Drop a xx s: fumo NON erogato · …»). La durata richiesta è ridotta al limite dell'ESP invece di essere rifiutata (la scelta 5000 ms con limite 2000 ms falliva). Nuova regola **Intervallo** (fumo periodico mentre suona la musica) oltre a **Drop**. Servono sempre: «cue automatici sui drop» abilitato + conferma collegamenti della sessione + ESP armato.

## Limiti
- I relè sono meccanici: non sono uno strobo elettronico. Con 110–150 ms si ottengono circa 3–5 lampi/s. Verifica portata di relè e lampade; attenzione alla fotosensibilità.
- Non portati qui da NEXUS 3.8: riferimento ritmo digitale WASAPI, modalità Ibrida con loopback, regole fumo basate su audio digitale. Servono una migrazione a parte.
- I file WPF modificati (NexusLink, NexusIntegratedDesk, NexusSettingsDesk) non sono stati compilati su Linux: lo fa lo script di installazione su Windows. Nessuna prova su hardware reale.
- Test: Tests 673/673, ChoreoTests 86/86, StudioTests, NexusIntegrationTests (compresi i nuovi), Analysis nexus_227/228 OK. test_analyze/test_drops/test_revision_r1 richiedono librosa e non sono stati eseguiti.
