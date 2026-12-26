# PulseLight + NEXUS 2.2.6 RC1 — motore ESP rapido, impostazioni integrate

## Cosa cambia

- **Tempi per ESP32 distinti** in `Impostazioni > NEXUS / ESP32 > Luci / regia`: ESP-CUCINA e ESP-MOBILE da **100 a 2000 ms**, regolabili anche durante un effetto live.
- **Sequenze NEXUS** campionate dal thread di rete a circa 12 ms anziché affidare ogni cambio al timer WPF da 50 ms: il clock rimane quello condiviso con Pulse Music. Non è un'asserzione sulla latenza fisica end-to-end.
- **Timeline rapida a suddivisioni musicali**: se la griglia dei beat è affidabile, cue ancorate ai beat anche a 100/150/200 ms; altrimenti griglia regolare entro le sezioni, senza restare fermi interi secondi.
- **Due piani musicali indipendenti**: l'ESP-CUCINA (sei luci CH1–6) e l'ESP-MOBILE (un solo relè CH1 che muove le quattro luci insieme) rispettano ciascuno il proprio intervallo. La partecipazione alla regia rimane separata.
- **Effetti live indipendenti**: GiroSingolo, Rimbalzo, Onda, Alternating, VorticeRapido, ZigZag, Triplette, Tunnel, Diagonali, BattitoDoppio, FlashDrop, All, Off. Avvio/stop per ciascuna scheda anche senza una canzone, in modalità MANUALE.
- **Limite confermato dall'ESP**: se chiedi 100 ms ma la scheda è configurata a 340 ms, la regia NON forza 100 ms. Puoi visualizzare e impostare separatamente il tempo fisico sui due nodi **solo disarmati e dopo conferma esplicita**.
- **Ottimizzazione grafica**: le migliaia di cue rapide sono rappresentate a risoluzione di pixel nel grafico, senza modificare la sequenza vera.

## COME SI USA

1. Estrai lo ZIP completo in una nuova cartella, quindi esegui `AVVIA-INSTALLAZIONE.cmd` (Windows 11 x64 e .NET SDK 10).
2. Apri **Impostazioni > NEXUS / ESP32 > Rete / abbinamento**, seleziona il tuo **abbinamento.json originale** e verifica gli IP. Il file privato NON è nello ZIP.
3. Vai a **Luci / regia**. Imposta gli intervalli desiderati dei due ESP. Premi **Leggi velocità reali degli ESP**; il valore fisico è confermato dalla scheda, non stimato.
4. Se desideri cambiare davvero il limite del firmware, **disarma entrambi** e usa **Applica le due velocità hardware**; rileggi i valori dopo ACK e prima di armare. I tempi inferiori a 340 ms richiedono verifica tecnica di relè e carico.
5. In manuale, dopo aver armato gli ESP e tolto il blackout, scegli l'effetto e premi **Effetto CUCINA** o **Effetto MOBILE**. Cambiare velocità aggiorna anche l'effetto già avviato. **Stop** ferma la sequenza scelta.
6. In regia AUTO il controllo manuale live viene disattivato e le due schede seguono la stessa traccia musicale con velocità indipendenti. In **Traccia NEXUS** puoi anche impostare un tempo minimo specifico per brano (0 = usa le velocità dei dispositivi).

## SICUREZZA E LIMITI HARDWARE

- Il loop software può campionare ogni ~12 ms, **ma un relè meccanico non commuta a 12 ms**. Il firmware originale impone un minimo di **100 ms alla riattivazione** e un tempo configurabile per i contatti. **100 ms di intervallo non significano 100 Hz di strobo.**
- L'usura, la capacità dei contatti, il tipo di lampada e l'inrush possono richiedere tempi superiori a 340 ms. **Non impostare frequenze elevate su relè meccanici o lampade non qualificati**. Per strobo autentico servono proiettori DMX/driver elettronici adatti.
- CH7 (comando remoto fumo) e CH8 (extra cucina) non entrano mai nelle sequenze veloci; l'uscita extra mobile CH2 è anch'essa esclusa.
- Consenso del fumo, timeout CH7, pausa minima, disarmo, blackout, failsafe e pairing non sono stati eliminati. Il firmware ESP non è stato modificato: non è necessario riflasharlo per le sole modifiche Windows.

## VERIFICHE

Controlli statici Python e sicurezza C++ superati nell'ambiente di preparazione. La compilazione WPF .NET 10 e i test C# devono essere eseguiti sul PC Windows: l'ambiente di preparazione non ha l'SDK .NET né i relè fisici. **Non considerare pronta la regia per un evento prima del collaudo con le schede e i carichi reali**.

Diagnostica: `BUILD-UNIFICATO.log` se l'installazione fallisce. In tal caso la procedura si ferma prima della pubblicazione/installazione della nuova build.
