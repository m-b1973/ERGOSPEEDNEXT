# Protocollo USB del sensore ErgoSpeed — note dalla sessione con il probe

Data: 7 dicembre 2026. Strumento: `ErgoSpeed.ProtocolProbe`. I log grezzi sono in `probe-log/` e non vengono salvati in git.

## Dispositivo

- **HID:** VID `0x0461`, PID `0x0020`, nome prodotto "ERGOSPEED HID".
- **Report in ingresso:** 65 byte (1 di ID report, sempre `00`, più 64 di dati).
- **Report in uscita:** 9 byte (1 di ID report più 8 di dati).
- **Report feature:** nessuno.

## Comportamento

| Prova | Risultato |
|---|---|
| `ascolta 3`, vecchio programma chiuso, filo fermo | 0 report |
| `ascolta 25`, vecchio programma chiuso, filo in movimento | 0 report: **il sensore trasmette solo dopo un comando di avvio** |
| `ascolta 25` mentre il vecchio ErgoSpeed è in acquisizione, filo in movimento | 892 report, 7136 campioni: Windows consegna i report in ingresso a tutti i programmi che hanno aperto il dispositivo |

## Formato dei report in ingresso (decodifica verificata)

Ogni report contiene **8 record da 8 byte**, ai byte 1–64. Il byte 0 è l'ID del report.

| Offset nel record | Dimensione | Significato |
|---|---|---|
| 0 | 1 byte | marcatore `0x24` (carattere `$`), presente in 7136 record su 7136 |
| 1–2 | uint16 little-endian | posizione del filo in mm |
| 3–6 | int32 little-endian | intervallo dal campione precedente, in tick di un clock a **12 MHz**. Il segno indica il verso: negativo quando il filo rientra (posizione che scende). |
| 7 | 1 byte | sempre uguale nella stessa posizione del report (07, 0F, AE, 58, 30, 12, …): riempitivo senza significato |

L'ultimo byte del report (indice 64, fuori dai record) vale sempre `0x4F`.

**Verifiche sul log di 25 s:**
- **Posizione:** tra un record e il successivo cambia sempre di −1, 0 o +1 mm.
- **Segno dell'intervallo:** concorde con il verso del movimento in 7075 casi su 7075.
- **Tempo ricostruito** come somma di |intervallo| / 12 000 000: 25,20 s, contro i 25 s di ascolto.
- **Velocità massima calcolata:** 1,36 m/s. Posizioni tra 4 e 1168 mm.

**Da fermo** il sensore invia un campione ogni 2 687 095 tick, cioè 0,2239 s, con la posizione invariata: un report con 8 record uguali ogni circa 1,8 s. È lo stesso `dt` da fermo che compare nei CSV del vecchio programma, che salva questi valori convertiti in secondi.

**Campione per il nuovo programma:**
- tempo = somma cumulativa di |intervallo| / 12 MHz;
- posizione = valore in mm.

## Comando di avvio: ancora da trovare

Il sensore non trasmette senza un comando. Indizi raccolti leggendo l'eseguibile originale (`ergospeed_2023.exe`, solo lettura):
- **Vicino a "start acquisizione"** c'è la stringa `$Z`. Il `$` è lo stesso marcatore dei record: ipotesi principale, `$Z` è il comando di avvio.
- **Altri testi:** "Comando … eseguito / non eseguito", "nak", "Errore, nessuna risposta!", "Abilitati canali:", "ascii" / "binario". Fanno pensare a un protocollo a comandi ASCII con risposta di conferma.
- **Vicino a "Scheda tipo":** frammenti brevi (`V `, `St`, `ua`, `Fil`), forse altri comandi (versione, stato).

**Prossime prove possibili:**
1. inviare `$Z` con `ascolta 15 --invia "00 24 5A"`, con il vecchio programma chiuso;
2. se non basta, catturare il comando reale con USBPcap e Wireshark (driver da installare, serve il consenso dell'utente).

Non si sa ancora come **fermare** l'acquisizione, né se servono comandi di configurazione prima dell'avvio.
