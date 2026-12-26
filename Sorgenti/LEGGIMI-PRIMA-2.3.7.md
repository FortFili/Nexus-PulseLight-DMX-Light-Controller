# PulseLight + NEXUS 2.3.7 RC1 — Revisione mirata di stabilità e audio digitale

**Base:** 2.3.6 RC1 completa. Firmware ESP32 e protezioni delle uscite invariati.

## Difetti identificati e corretti

1. **WASAPI WAVE_FORMAT_EXTENSIBLE.** Prima venivano interpretati come float a 32 bit anche flussi PCM a 32 bit; quelli a 24 bit venivano ignorati. Ora il sottotipo PCM/IEEE_FLOAT è identificato esplicitamente e il decodificatore supporta PCM 16, 24 e 32 bit e float 32 bit.
2. **Stereo in controfase.** L'analisi faceva la media con segno dei canali: con canali opposti poteva ottenere zero nonostante fosse presente musica. Ora l'analizzatore seleziona per ciascun frame il campione di maggiore ampiezza tra i canali, mantenendo il segno e scartando NaN.
3. **Uscita audio scollegata / servizio audio riavviato.** `RecordingStopped` ora marca la cattura come non operativa; la regia tenta il recupero a intervalli di almeno 5 secondi, senza avviare un secondo motore e senza riattivare una cattura arrestata manualmente.
4. **Tempo obsoleto nei break.** Dopo oltre un secondo di quiete consecutiva, la fiducia nel BPM precedente viene annullata; le percussioni successive ripartono come nuova frase anziché riutilizzare dati ormai non attendibili.
5. **Diagnostica Console 2.** Mostra se WASAPI è in fase di recupero.

Non sono stati aumentati i ritmi fisici dei relè, le soglie del firmware, l'emissione laser o i limiti di stroboscopia: ogni carico deve rispettare le specifiche del costruttore. CH7 fumo, CH8 extra e Mobile CH2 rimangono esclusi dalla regia digitale.

## Test effettivamente richiesti

`AVVIA-INSTALLAZIONE.cmd` compila prima la WPF .NET 10 ed esegue le regressioni C# (inclusi nuovi test PCM), poi i contratti Python. `Analysis/test_nexus_237.py` è un controllo statico addizionale, non dimostra l'esecuzione di Windows. Testare con un brano intero, con uscita WASAPI PCM/float, in pausa, in silenzio, con cambi di dispositivo, e verificare che la timeline pronta rimanga prioritaria.

**Collaudo fisico:** iniziare con fumo, laser fisico e carichi disconnessi. Non disabilitare brownout / watchdog / failsafe. Il problema elettrico di ESP-CUCINA non è risolvibile con questa modifica.

## Stato delle verifiche

Compilazione WPF e test C# su Windows: **da eseguire**. Verifica audio reale, dispositivi ESP e USB-DMX: **da eseguire**. Nessuna dichiarazione di versione definitiva prima di questi collaudi.
