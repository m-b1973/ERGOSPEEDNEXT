# Piano 10 — Correzione e divisione delle serie salvate (1.0.21)

Richiesta dell'utente del 24/12/2026: correggere dopo il salvataggio esercizio, carico e massa corporea; dividere una
serie che contiene due esercizi (es. 3 ripetizioni "Squat 90°" e 3 "Squat parallelo" registrate come "Squat").

## Decisioni

- Una serie resta **un esercizio e un carico**: niente esercizio per ripetizione. Una serie mista si **divide** in due
  serie della stessa sessione, una dopo l'altra (le seguenti scalano di un posto).
- Ogni correzione **ricalcola dai campioni** (AnalisiSerie, come l'importazione dei grezzi) con l'esercizio, il carico e
  la massa nuovi. Le serie importate da riepilogo (senza campioni) cambiano solo esercizio e carico; la perdita si rivaluta.
- Le ripetizioni escluse restano escluse se il numero di ripetizioni non cambia.
- Perdita: si tiene la soglia usata allora (SogliaUsata) e la metrica della serie; il profilo come riferimento resta
  solo se l'esercizio non cambia.
- Correzioni possibili su una serie: esercizio (anche nuovo, "come questo" con un altro nome), carico, massa corporea
  della sessione (vale per tutte le serie e si corregge anche nello storico della massa), e "cambia l'esercizio anche
  nelle altre serie di quell'esercizio della sessione".
- **Divisione**: dopo la ripetizione k; taglio dei campioni a metà della pausa tra la fine della ripetizione k e l'inizio
  della k+1 (squat: in piedi; trazioni: appesi). I tempi dei campioni restano quelli originali. Ogni parte ha esercizio e
  carico propri e viene rianalizzata; se una parte non dà il numero di ripetizioni atteso compare un avviso.
- **Unione**: solo tra le parti di una divisione (stesso DivisaDa, consecutive): campioni concatenati, esercizio e carico
  della prima parte.
- **Profili** della sessione toccati (esercizio vecchio o nuovo, o tutti se cambia la massa) si ricalcolano sul posto
  (stesso Id, così i riferimenti delle serie restano). Se non sono più calcolabili si eliminano. Tutto si mostra in
  anteprima (es. «1RM 86,0 → 92,0 kg») e si applica solo dopo conferma, in una sola transazione, dopo un backup.
- Traccia: colonna Serie.Correzioni con una riga per correzione ("24/12/2026: carico 40 → 70 kg"), mostrata nella
  tabella delle serie dello Storico.

## Passi

1. Migrazione 11: `Serie.Correzioni TEXT`, `Serie.DivisaDa INTEGER`; lettura in SerieSalvata e RiepilogoSerie.
2. `Archivio.ApplicaCorrezione(CorrezioneArchivio)`: massa, serie riscritte, serie nuova (con scalatura degli Ordine),
   serie tolta (unione), profili riscritti/eliminati, in una transazione.
3. `CreazioneProfilo.Calcola` dai dati in memoria (usato anche da Crea).
4. `ErgoSpeed.Live.CorrezioneSerie`: Prepara / PreparaDivisione / PreparaUnione → AnteprimaCorrezione (cambiamenti e
   avvisi in italiano), Applica.
5. Storico: pulsanti "Correggi…", "Dividi…", "Unisci" sotto la tabella delle serie; finestre CorreggiSerieWindow e
   DividiSerieWindow con anteprima; colonna "Correzioni".
6. Test (archivio, correzione, divisione, unione, profili), versione 1.0.21, installer, commit e push.
