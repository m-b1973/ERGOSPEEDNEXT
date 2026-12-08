# Collaudo del piano 4: archivio atleti, storico, importazione, impostazioni

**Data:** 8 dicembre 2026
**Programma:** ErgoSpeedNext.exe (branch `piano-4`), sensore USB vero (scheda tipo 3)
**Chi ha provato:** l'utente, con il programma aperto e il sensore collegato

## Prove

| Prova | Esito |
|---|---|
| Atleti: creazione, squadre, ricerca, filtro, modifica del nome visibile in Allenamento | ok |
| Serie di squat con il sensore vero, poi visibile in Storico con barre e traccia | ok |
| Importazione della registrazione grezza "2024 11 02 13 14 26.csv": 1 serie, 5 ripetizioni, data dal nome del file | ok |
| Importazione del riepilogo "squat 2024 11 02 13 14 31.csv" | ok |
| Seconda importazione dello stesso file: avviso e conferma richiesta | ok |
| Impostazioni: ampiezza minima, valori non validi rifiutati | ok |
| Soglia di perdita personale | ok |
| Eliminazione di un atleta con conferma | ok |
| Backup manuale | ok |
| File originali in `ergospeed_2023\prova\matteo` invariati (nomi, dimensioni, date) | ok |

I file sono stati importati da copie in `probe-log\import-originali`. Gli originali sono stati solo letti.

## Difetti trovati e corretti

1. **Tabella delle ripetizioni (Storico e Allenamento):** le righe avevano lo sfondo bianco, con il testo chiaro quasi illeggibile. Lo stile delle righe partiva da quello classico di WPF. Ora lo sfondo della riga è trasparente.
2. **Grafico a barre:** l'asse orizzontale mostrava valori come 0,4, 1,2, 2,6. Ora c'è una tacca per ripetizione (1, 2, 3…).
3. **Filtri per data dello Storico:** i campi erano troppo stretti e il testo "Selezionare una data" veniva tagliato. Ora sono più larghi.
4. **Copie dei file da importare:** erano sparite da `probe-log\import-originali` durante il collaudo, per un motivo non chiarito. Sono state copiate di nuovo dall'originale, sempre in sola lettura.

## Note

- Nel piano il file grezzo e il riepilogo hanno i nomi scambiati. Il programma riconosce comunque il tipo da solo.
