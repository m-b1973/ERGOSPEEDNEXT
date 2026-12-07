# Collaudo del piano 3 — 7 dicembre 2026

Programma: ErgoSpeedNext.exe (branch `piano-3`), Windows 11, sensore ErgoSpeed USB 0461:0020 (scheda tipo 3).

## Prova con il simulatore (Task 8)

Registrazione `registrazione_2024-11-02.csv`, Squat, massa 80 kg, carico 10 kg: 5 ripetizioni comparse durante la
serie, grafici aggiornati, messaggio "Serie 1 salvata: 5 ripetizioni.".

## Prova con il sensore vero (Task 9)

| Prova | Esito |
|---|---|
| Barra di stato all'avvio | "Sensore collegato (scheda tipo 3)", verde |
| Tre serie di squat cambiando solo il carico (10, 20, 30 kg) | Salvate con ordine 1, 2, 3 nella stessa sessione (4, 6, 4 ripetizioni); ripetizioni visibili subito dopo la fine (entro circa mezzo secondo, secondo l'utente) |
| Ctrl+Z durante la seconda serie | Ultima ripetizione grigia, salvata come esclusa (1 esclusa su 6) |
| Ripetizione volutamente lenta | Numero grande rosso e segnale acustico |
| Cavo staccato durante una serie | Messaggio rosso "serie interrotta e salvata", barra rossa; serie salvata con stato Interrotta (3 ripetizioni); riattaccato il cavo, "collegato" dopo ~12 s e serie successiva normale |
| Spazio nel campo "Nuovo atleta" | Nessuna serie avviata |
| Chiusura con la X durante una serie | **Prima prova: serie salvata ma finestra rimasta aperta** (vedi sotto). Dopo la correzione: serie salvata (4 ripetizioni) e programma chiuso |
| Sensore libero dopo la chiusura | `ProtocolProbe elenca` trova 0461:0020 |

## Difetti trovati e corretti

1. **Finestra non chiusa con una serie in corso.** Con il sensore USB lo stop termina senza una vera attesa, quindi
   `Close()` veniva chiamato dentro l'evento `Closing` e WPF lo ignorava. Ora `Close()` è rimandato con
   `Dispatcher.InvokeAsync`.
2. **Chiusura del sensore all'uscita.** `DisposeAsync().Wait()` sul thread grafico aspettava sé stesso fino al timeout di
   2 s e il canale USB non veniva chiuso in modo pulito. Ora `DisposeAsync` gira su un thread del pool.

Il ritardo di comparsa delle ripetizioni non è stato misurato con uno strumento: l'utente lo ha giudicato entro il
mezzo secondo. La taratura verso i 200 ms della specifica §3 resta aperta.
