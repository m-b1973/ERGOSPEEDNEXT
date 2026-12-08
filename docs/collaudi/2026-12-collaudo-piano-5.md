# Collaudo del piano 5: profili carico-velocità e forza-velocità, 1RM, zone

**Data:** 8 dicembre 2026
**Programma:** ErgoSpeedNext.exe (branch `piano-5`), sensore USB vero
**Chi ha provato:** l'utente, con il programma aperto e il sensore collegato

## Prove

| Prova | Esito |
|---|---|
| Sessione di profilo a carichi crescenti, intestazione "sessione di profilo", riferimento "rif. serie" | ok |
| Creazione del profilo dalla sessione: 1RM, R², F0, V0, Pmax, grafici, tabella delle zone | ok |
| Serie a un carico dentro l'intervallo del profilo: "rif. profilo" con la data; fuori intervallo: "rif. serie" | ok |
| Zona obiettivo 60–70: zona in m/s nell'intestazione, ripetizioni fuori zona gialle; zona 80–70 rifiutata | ok |
| Ritardo: numero grande subito dopo la salita, nessuna ripetizione che compare e sparisce su una salita lenta | ok |
| Scheda atleta: ultimo profilo dello squat | ok |
| R² minimo 0,99: avviso ⚠ e "rif. serie"; poi riportato a 0,90 | ok |
| Confronto nel tempo: due rette con le date in legenda | ok |
| Eliminazione di un profilo con conferma | ok |

## Difetti trovati e corretti

Nessuno durante il collaudo. La revisione finale del branch aveva trovato due problemi, corretti prima del collaudo:

1. **Profilo eliminato mentre una serie lo usa:** il salvataggio falliva e la serie finiva solo nel file di emergenza. Ora la serie si salva senza il collegamento al profilo.
2. **Sessione senza MPV (importata da un riepilogo):** con la metrica MPV il messaggio era fuorviante. Ora spiega di scegliere "velocità media".

## Note

- Il fermo atteso dal vivo è 0,16 s e non 0,10 s come scritto nel piano. Con 0,10 s, su una salita lenta, una ripetizione compariva e poi spariva, perché il sensore consegna i campioni a gruppi di 8 mm.
