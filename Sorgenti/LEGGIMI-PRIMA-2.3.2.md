# PulseLight + NEXUS 2.3.2 RC1 — Regia e sorgenti audio

Base: 2.3.1 RC1 con correzione CS1501. Modifiche solo lato PC e test. Nessun aggiornamento ESP necessario.

## Correzioni principali

1. Un unico arbitro (Core/MusicSourcePolicy.cs) decide la sorgente per entrambe le regie:
   - timeline precomposta quando Pulse Music conferma PLAY, il clock è valido e la partitura è disponibile;
   - WASAPI solo se Pulse Music conferma PLAY, non c'è una timeline utilizzabile e il dispositivo di acquisizione è attivo;
   - pausa, blackout, clock non aggiornato e uscita silenziosa non autorizzano effetti digitali autonomi.
   Nota: una timeline valida con il clock temporaneamente non predicibile NON avvia WASAPI.
2. Il loopback ora emette un frame di SILENZIO quando mancano campioni nuovi: NAudio può smettere di inviare DataAvailable quando non c'è suono.
3. Durante la regia precomposta, i pattern ESP vengono silenziati nei tratti PCM a energia bassissima e tornano attivi con la musica. Anche l'ESP-MOBILE segue questa regola.
4. La scena ESP d'attesa è STATICA e viene applicata soltanto quando il player non sta suonando. Non gira più come un effetto durante un brano silenzioso.
5. WASAPI ESP + DMX: buio reale in assenza audio; colori/dimmer più dinamici e movimenti pan/tilt più visibili quando la sessione autorizza i motori. Limiti calibrati e divieti manuali rimangono applicati.
6. All'ingresso in AUTO gli eventuali effetti live ESP precedenti vengono fermati. Nuovi comandi manuali effettuati DURANTE AUTO rimangono possibili.
7. Passaggio fallback→timeline con breve raccordo DMX. Nessun nuovo motore di playback, nessuna modifica a CH7/CH8.

## Verifiche e limiti

- PASS: test Python statici di contratti sorgente e regressioni esistenti.
- PASS: 128 combinazioni modellate di precedenza della sorgente; 1.024 combinazioni modellate di isolamento canali.
- Nuovi test C# in NexusIntegrationTests: transizioni di sorgente, 600 frame audio già esistenti, quiet frame DMX/ESP, movimento esplicitamente autorizzato e partitura con un tratto di silenzio.
- NON ESEGUITI qui: compilazione .NET 10/WPF, test C# sul runtime Windows, loopback WASAPI reale, uscita DMX/ESP fisica.
- Test Python esteso test_drop_scenarios.py non terminato nel limite disponibile; non segnato PASS.

## Come provare

Estrai lo ZIP in una NUOVA cartella (non sovrascrivere l'installazione funzionante), quindi AVVIA-INSTALLAZIONE.cmd.
L'installer esegue build, test C#, regia Python e UI smoke test prima di installare.

Test pratico con carichi di prova e senza fumo: (a) brano preparato: Regia / Audio digitale mostra "TIMELINE PRIORITARIA"; (b) brano non preparato ma in PLAY: "FALLBACK DIGITALE"; (c) pausa: standby statico; (d) 1 secondo di silenzio nel brano: ESP senza inseguimento e DMX digitale spento; (e) ritorno della timeline: niente doppia regia; (f) motori teste: devi autorizzare MOVIMENTO nella barra Sessione e in Regia musicale.

ATTENZIONE: per le teste DMX mantieni i limiti meccanici calibrati. Per i relè elettromeccanici non scegliere intervalli inferiori alle specifiche dichiarate. Strobo e forti lampi possono essere rischiosi per persone fotosensibili.
