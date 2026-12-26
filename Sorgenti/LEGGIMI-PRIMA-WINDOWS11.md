> **FIX-STAGE (12 dicembre 2026):** `Analysis/test_stage_math.py` aggiornato ai gruppi fisici A/B/C, eseguito automaticamente dall’installer. Leggi `FIX-STAGE-LEGGIMI.md` per risultati e limiti.

# PulseLight + NEXUS Studio 2.2.0 RC2

Versione di revisione UI e palco. **Non disinstallare la tua versione funzionante fino a collaudo riuscito.**

## Compilazione e installazione

Da PowerShell, dopo aver estratto **tutto** lo ZIP, apri la cartella che contiene `COMPILA-E-INSTALLA-UNIFICATO.ps1` ed esegui:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\COMPILA-E-INSTALLA-UNIFICATO.ps1
```

Il controllo verifica: compilazione WPF net10, test C# dei quattro progetti, pubblicazione Windows x64, smoke UI senza hardware, strumenti di analisi Python, quindi installazione in `%LOCALAPPDATA%\Programs\PulseLight-NEXUS` e collegamento desktop. Errore = installazione interrotta. Il programma viene copiato solo dopo le verifiche.

I firmware inclusi restano quelli originali; NON è necessario caricarli per questa revisione. Il file privato di abbinamento non è presente nello ZIP e non va condiviso.

## Nuova console

- Palco: `Modifica palco` per spostare. `Shift+rotella` sopra un oggetto per orientarlo di 15°. Nell'inspector puoi ruotare di ±15°, +90° oppure specificare un angolo e salvarlo.
- Un clic su DMX apre i suoi controlli; un clic su NEXUS apre i propri controlli. Selezionare un'icona non accende un relè.
- Configurazione: `Impostazioni` → categorie distinte PulseLight/DMX, NEXUS/ESP32, Musica, Sistema.
- Il simbolo ruotato **non muove fisicamente la testa** e non modifica il suo `PreviewYaw/PreviewPitch` di calibrazione.
- Tutti i comandi di emergenza e le conferme fisiche sono mantenuti.

Vedi `AUDIT-UNIFICATO-2.2.0-RC2.md` per risultati e limiti dei test.
