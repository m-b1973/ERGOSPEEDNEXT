# Collaudo del piano 7: report PDF, Excel e CSV

**Data:** 12 dicembre 2026
**Programma:** ErgoSpeed Next su `main` (dd49c08), quindi con le colonne del piano 8 e della revisione delle metriche
**Dati:** copia dell'archivio reale (12 sessioni, 3 atleti), così l'archivio vero non viene toccato
**Chi ha provato:** Claude. I report sono stati generati con lo stesso codice dei pulsanti e controllati file per file; i PDF sono stati convertiti in immagini e guardati pagina per pagina. Le prove che servono a vedere l'app o Excel sono elencate in fondo, da fare a mano.

## Prove

| Prova (passo del piano) | Esito |
|---|---|
| 1. PDF della sessione con più serie (francesco bracci, 09/12/2026 11:28, 3 serie di squat, sessione di profilo) | ok. 6 pagine: intestazione con atleta, data, tipo, massa ed esercizi; "In breve" con la migliore per esercizio e la tabella delle serie; per ogni serie il grafico salita (blu) e discesa (arancione) e la tabella con le colonne Ecc.; "–" dove manca la discesa (prima ripetizione); glossario; pagina del profilo creato dalla sessione; numeri di pagina "pagina x di 6". |
| 2. Excel della sessione | ok. Foglio "Ripetizioni": 13 ripetizioni, 51 colonne, 16 della discesa. I valori sono numeri veri, non testo, e dove manca la discesa la cella è vuota (3 righe). Nessun "–", "NaN" o "∞" nelle celle. Foglio "Profili": il profilo dell'atleta. |
| 3. CSV delle ripetizioni | ok. Inizia con il segno UTF-8 che serve a Excel, separatore ";", virgola decimale, 51 colonne. Caratteri speciali corretti (per esempio "m/s²"). |
| 4. CSV dei campioni di una serie acquisita | ok. 5408 campioni su due colonne, "Tempo (s);Posizione (mm)". |
| 5. Excel del periodo (un atleta, ultimi 30 giorni) | ok. 2 sessioni attese e 2 esportate; fogli Ripetizioni e Profili. |
| 6. PDF dei profili dell'atleta (paola bella, francesco bracci) | ok. Numeri chiave, avviso arancione sull'R² forza-velocità basso (0,747, dato reale), quattro grafici con Pmax in rosso, zone dal 40 al 100%, frase "un solo profilo" al posto dell'andamento, nota sulla massa corporea, glossario. |
| 7. File già aperto da un altro programma | ok nel codice di esportazione: il salvataggio su un file bloccato dà un errore di file in uso (IOException), che l'app trasforma nel messaggio rosso con il consiglio di chiuderlo. Il messaggio nell'app non è stato visto (vedi sotto). |
| Pulsanti "Excel" e "Report PDF" nello Storico | ok. Salvano il file e mostrano "Salvato: …"; il PDF si apre da solo. |

## Difetti trovati

Nessun difetto nei report.

## Note

- **Carico ottimale "–" nel profilo di francesco bracci.** Con questi tre punti il calcolo dà un carico negativo, quindi il report scrive "–". È il minore "carico ottimale negativo" già annotato nel piano 6.
- **Casi che l'archivio reale non contiene**, quindi non visti sui dati veri: ripetizioni escluse (righe grigie), serie importate da riepilogo (messaggio sul CSV dei campioni), atleta senza profili (frase esplicativa). Sono coperti dai test automatici dei report.
- **Incidente durante la prova automatica dell'app.** Pilotando il dialogo "Salva con nome", due prove hanno salvato con il nome proposto nella cartella Documenti: un PDF e due Excel di "paola bella 2026-12-09 12.35". Sono stati spostati subito nella cartella temporanea della prova; in Documenti non è rimasto nulla. Le prove con il dialogo si fanno a mano.

## Da provare a mano (5 minuti)

1. Storico, una sessione, "Excel": aprire il file in Excel e guardare che i numeri siano allineati a destra.
2. Con quell'Excel ancora aperto, rifare "Excel" sullo stesso file: deve comparire il messaggio rosso con il consiglio di chiuderlo, senza chiusure dell'app.
3. "CSV ripetizioni": aprirlo con doppio clic in Excel e controllare colonne separate e lettere accentate.
4. Filtri dello Storico che non trovano niente (per esempio un intervallo di date senza sessioni), poi "Excel del periodo": deve comparire un messaggio, senza nessuna finestra.
5. Atleti, scheda di un atleta, "Report PDF dei profili": si apre il PDF.
