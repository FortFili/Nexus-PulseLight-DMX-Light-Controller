# Collaudo regia NEXUS rapida 2.2.6 RC1

1. Con lampade fisiche scollegate (o carichi di test idonei), eseguire compilazione Windows e `NexusIntegrationTests`.
2. Verificare che entrambe le schede siano ONLINE e DISARMATE, che le velocità fisiche siano lette, e che la scrittura venga rifiutata se armate.
3. Se i contatti sono certificati per il ciclo richiesto, scegliere 340/250/200/150/100 ms e confermare la configurazione sul dispositivo, quindi leggerla di nuovo.
4. Dopo arma e ripristina blackout, provare ciascun effetto live; cambiare intervallo mentre è in esecuzione. Lo stato mostrato sul palco deve essere quello dichiarato dall'ESP, non solo il valore desiderato.
5. Prova regia automatica: testare canzone lenta, veloce, senza beat affidabile, drop, fine brano, pausa e cambio brano. Controllare che la sequenza rispetti il limite impostato individualmente.
6. Disarmare durante l'effetto, causare perdita Wi-Fi (con uscita a bassa energia), verificare OFF/failsafe. Al ritorno Wi-Fi non riarmare automaticamente.
7. Con CH7 fumo NON collegato o con carico di simulazione, verificare che nessun effetto luci lo attivi. Test CH7 separato e solo sotto supervisione, secondo il manuale del produttore.
8. Verificare che CH8 e MOBILE CH2 rimangano indipendenti e che il routing DMX non cambi.

NOTA: i test C++/Python non sostituiscono il collaudo su hardware e non certificano la velocità reale.
