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
| 1–2 | int16 little-endian (con segno) | posizione del filo in mm |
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

## Comandi (catturati con USBPcap e verificati)

**Come sono stati trovati.** Cattura USB con USBPcap 1.5.4.0 (`strumenti/cattura-usb.ps1`) mentre il vecchio ErgoSpeed si apriva, avviava e fermava l'acquisizione. Del file è stato analizzato solo il traffico del sensore (bus 2, indirizzo 5); l'estratto è in `probe-log/cattura-solo-sensore.txt`.

**Formato.** I comandi sono **report in uscita di 8 byte** sull'endpoint interrupt OUT `0x01`: carattere `$`, una lettera ASCII, sei byte a zero. Con HidSharp si scrivono 9 byte, perché il primo è l'ID del report `00`.

| Comando | Byte | Effetto osservato |
|---|---|---|
| `$T` | `24 54 00 00 00 00 00 00` | ferma l'acquisizione. Il vecchio programma lo invia anche prima di ogni altro comando. |
| `$D` | `24 44 00 00 00 00 00 00` | identificazione: il sensore risponde con un report di 64 byte che inizia con `24 03 …`. Il `03` corrisponde con ogni probabilità a "Scheda tipo 3"; il resto non è ancora interpretato. |
| `$F` | `24 46 00 00 00 00 00 00` | **avvia l'acquisizione**: da quel momento il sensore invia i report con i record descritti sopra |

**Sequenza del vecchio programma:**
1. all'apertura: `SET_IDLE`, la richiesta standard HID che Windows invia all'apertura del dispositivo;
2. poi `$T`, `$D`;
3. su AVVIA: `$T`, `$F`;
4. su STOP: `$T`.

**Verifica con il probe** (7/12/2026, sensore fermo a 27 mm):
- `ascolta 6 --invia "00 24 46"`: 3 report a 1,80 s, 3,59 s e 5,38 s, ciascuno di 8 record da fermo (±2 687 097 tick);
- `ascolta 5 --invia "00 24 54"`: un ultimo report, poi silenzio;
- `ascolta 4` senza comandi: 0 report.

Durante la verifica il vecchio ErgoSpeed era aperto ma non acquisiva: dopo `$T` il sensore è rimasto muto.

**Ancora da chiarire, non bloccante:**
- il significato completo della risposta a `$D`;
- se esistono altre lettere per configurare il sensore (frammenti nell'eseguibile come `$Z`, `V `, `St`: `$Z` non viene inviato nella sequenza normale).

## Collaudo del piano 2 (7/12/2026)

Prove con `ErgoSpeed.ProtocolProbe` sul sensore reale (scheda tipo 3).

**1. Acquisizione con il nuovo codice** (`acquisisci 20`): 5512 campioni, 3 ripetizioni (960, 896, 885 mm).
Il collaudo ha trovato due difetti, poi corretti con un test ciascuno:
- **Risposta a `$D`:** riscrive solo i primi byte del buffer del sensore; il resto è il report di dati precedente, con i marcatori `0x24`. Non si distingue quindi da un report di dati. Si legge il tipo di scheda dal primo report che arriva dopo `$D`, dopo aver smaltito l'ultimo report che il sensore manda dopo `$T`.
- **Posizione:** è un **int16 con segno**. Con il filo sotto lo zero il sensore manda `FF FF`, cioè −1 mm (prima veniva letto come 65535).

**2. Scollegamento del cavo durante l'acquisizione:**
- HidSharp non sempre segnala lo scollegamento con un errore: a volte le letture continuano solo a scadere.
- `SensoreUsb` ora verifica la presenza del sensore dopo ogni secondo senza dati.
- Esito: `NonCollegato` dopo circa 3 s, poi `Collegato` (scheda tipo 3) al ricollegamento, senza ripartire da solo. Nessun crash.

**3. Confronto con il vecchio ErgoSpeed 1.3.20.** Il vecchio programma acquisiva, mentre il probe ascoltava in modo passivo (`ascolta 30`, poi `decodifica` e `analizza`).
- **Ampiezza della fase concentrica:** il nuovo codice trova 5 ripetizioni, il vecchio 4. La prima del nuovo (828 mm) il vecchio non la conta. Le altre coincidono entro ±1 mm:

  | Rip. vecchio | Spost. vecchio (mm) | Ampiezza nuovo (mm) | Differenza |
  |---|---|---|---|
  | 1 | 871 | 870 | −1 |
  | 2 | 887 | 888 | +1 |
  | 3 | 860 | 861 | +1 |
  | 4 | 828 | 828 | 0 |

- **Velocità di picco:** 1173/1251/1183/1327 mm/s nel vecchio, 1,14/1,20/1,16/1,29 m/s nel nuovo (differenza 2–4%).
- **Velocità media:** fino al 10% più alta nel nuovo, perché l'inizio e la fine della fase sono rilevati in modo diverso (vedi specifica §6).
- **File del vecchio programma vuoto:** era spento "MEMO DATI". Senza quel pulsante attivo il vecchio programma non tiene i campioni da salvare.
