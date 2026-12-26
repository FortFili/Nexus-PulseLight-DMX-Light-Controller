# PulseLight + NEXUS 2.2.0 RC2 — FIX PARENT

## Crash risolto a livello di sorgente
Il log utente del 12 dicembre mostra `InvalidOperationException` in `BuildSessionBar()` (`SessionDesk.cs`, precedente riga 23): `sessionReadout` era usato come contenuto della scheda e come intestazione `Expander.Header`. Un elemento WPF non può avere due genitori logici.

Il FIX usa due `TextBlock` distinti (`sessionReadout`, `sessionHeaderReadout`) e copia lo stato testuale anche nell'intestazione. Nessuna modifica a regia, DMX, chiavi, ESP32, firmware o alla sicurezza dello show.

## Verifica
- Test statico mirato: `py -3.12 Analysis\test_wpf_session_parent.py` (facoltativo).
- Esegui lo script `COMPILA-E-INSTALLA-UNIFICATO.ps1` su Windows 11: compila, esegue i test e `--smoke-ui` (senza hardware, obbligatorio).
- Altri errori WPF di runtime non sono esclusi. La compilazione e lo smoke test Windows dopo la patch vanno ancora verificati. Non attribuire a questa modifica altri fix non dimostrati.

## Versione
La versione pubblicata interna può continuare a visualizzare 2.2.0-RC2, perché questa è una correzione mirata di avvio, non una nuova funzionalità.
