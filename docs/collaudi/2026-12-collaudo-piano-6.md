# Collaudo del piano 6: fase eccentrica, curve della potenza, confronto tra sessioni

**Data:** 9 dicembre 2026
**Programma:** ErgoSpeedNext.exe (branch `piano-6`), sensore USB vero
**Chi ha provato:** l'utente, con il programma aperto e il sensore collegato

## Prove

| Prova | Esito |
|---|---|
| Squat dal vivo: riga "Discesa x s · y m/s" sotto il numero grande, colonne della discesa nella tabella | ok |
| Stacco da terra (inizia in salita): la riga "Discesa" si riempie a fine discesa, senza secondo bip | ok |
| Storico: barre affiancate concentrica (blu) ed eccentrica (arancione), colonne della discesa | ok |
| Profili: grafici carico-potenza e potenza-velocità con i punti misurati e Pmax in rosso sul picco | ok |
| Confronto tra due sessioni dello stesso atleta: tabella per carico e grafico con le date | ok |
| Profili, creazione guidata a passi (dopo la correzione) | ok |

## Difetti trovati e corretti

La revisione finale del branch aveva trovato un problema, corretto prima del collaudo:

1. **Esercizi che iniziano in salita:** la riga "Discesa" dal vivo restava "–" per tutta la serie. Ora si aggiorna quando la discesa si chiude.

Durante il collaudo:

2. **Creazione del profilo poco intuitiva:** la schermata Profili ora ha un riquadro "Nuovo profilo" con la spiegazione e tre passi numerati. Il bottone dice da quale sessione crea il profilo. Se non ci sono sessioni utilizzabili compare cosa fare in Allenamento. A destra c'è il titolo del profilo mostrato.
3. **Profili doppi:** dopo la creazione veniva riselezionata un'altra sessione ed era facile creare due volte lo stesso profilo (due profili identici del 08/12). Ora da una sessione si crea un solo profilo per esercizio: per rifarlo si elimina prima quello vecchio.

## Note

- Le serie importate da un riepilogo hanno i dati della discesa (il file li contiene); "–" compare solo nei campi basati sull'MPV.
- Restano da sistemare in seguito: due spiegazioni diverse sul profilo forza-velocità (in alto e in basso), carico ottimale negativo con il punto Pmax non visibile, e i minori della finestra di confronto annotati nel registro.
