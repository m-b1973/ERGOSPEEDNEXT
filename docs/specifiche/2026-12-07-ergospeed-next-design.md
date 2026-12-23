# ErgoSpeed Next — Specifica di design

Data: 7 dicembre 2026
Stato: in revisione

## 1. Obiettivo

Rifare da zero il programma ErgoSpeed 2023, quello che legge l'encoder lineare a filo di Spinitalia, come applicazione Windows moderna per un allenatore che segue più atleti con l'allenamento basato sulla velocità.

Il nuovo programma deve:
- funzionare su Windows 11 senza registrare componenti a mano;
- avere un'interfaccia leggibile da lontano;
- correggere i difetti del programma vecchio;
- aggiungere archivio atleti, profili carico-velocità e forza-velocità, controllo della perdita di velocità e report.

### Contesto

Il programma attuale (`ergospeed_2023.exe`, versione 1.3.20) è scritto in Visual Basic 6. Il codice sorgente non è disponibile. Usa componenti ActiveX che vanno registrati a mano, tra cui le librerie grafiche di National Instruments. Su Windows 11 parte solo dopo aver registrato gli OCX in `SysWOW64`, altrimenti dà l'errore 339.

Difetti osservati nel vecchio programma:
- conta come ripetizioni anche movimenti minimi (una ripetizione da 1 mm e 0,08 s);
- la prima fase eccentrica include l'attesa prima del movimento (1,48 s);
- il grafico delle ripetizioni ha l'asse fisso tra 0 e 1, mentre i valori sono intorno a 1000 mm/s;
- l'indicatore di velocità va da −1 a +1, con velocità massima e limiti a 0;
- l'intestazione mostra "Atleta: ini" invece del nome dell'atleta;
- usa insieme mm/s, cm e mm.

## 2. Vincoli

- **L'originale non si tocca.** Nella cartella `ergospeed_2023` non si scrive, non si sposta e non si cancella nulla. Il nuovo progetto vive solo in `ErgoSpeedNext`. Se servono file dell'originale come dati di prova, si copiano.
- **Piattaforma.** Windows 10 e 11 a 64 bit. Applicazione C# su .NET 10 (versione a supporto lungo), distribuita con il runtime incluso, quindi sul PC non va installato nulla oltre al programma.
- **Nessuna dipendenza da registrare.** Niente ActiveX né COM.
- **Funziona offline.** Nessun servizio esterno: i dati restano sul PC.
- **Sensore.** Encoder Spinitalia collegato via USB come HID definito dal fornitore, VID `0x0461`, PID `0x0020`. Il vecchio programma lo identifica come "Scheda tipo 3".
- **Lingua.** Interfaccia in italiano.

## 3. Utenti e criteri di successo

L'utente è un allenatore o preparatore che lavora con più atleti, al PC accanto al bilanciere.

Il lavoro è riuscito se:
1. il programma si installa e parte su Windows 11 senza passaggi manuali;
2. legge il sensore in tempo reale, con la velocità della ripetizione mostrata entro 200 ms dalla sua fine;
3. sulla registrazione di prova del 2/11/2024 trova le 5 ripetizioni reali e nessuna fasulla (vedi §15);
4. per ogni atleta salva le sessioni e calcola profili carico-velocità e forza-velocità, 1RM stimato e perdita di velocità;
5. produce report PDF ed Excel per atleta e per sessione.

## 4. Architettura

Una soluzione .NET con questi progetti:

| Progetto | Responsabilità | Dipende da |
|---|---|---|
| `ErgoSpeed.Device` | Ricerca del sensore, comandi, decodifica dei pacchetti in campioni, ricollegamento automatico. Contiene anche il sensore simulato che rilegge le registrazioni. | HidSharp |
| `ErgoSpeed.Analysis` | Logica pura senza interfaccia: elaborazione del segnale, rilevamento delle ripetizioni, misure, perdita di velocità, profili carico-velocità e forza-velocità. | nessuna |
| `ErgoSpeed.Data` | Archivio SQLite, migrazioni, backup, importazione dei vecchi CSV. | Microsoft.Data.Sqlite |
| `ErgoSpeed.Reports` | Report PDF, esportazione Excel e CSV. | QuestPDF, ClosedXML |
| `ErgoSpeed.App` | Interfaccia WPF secondo lo schema MVVM, grafici. | ScottPlot.WPF, CommunityToolkit.Mvvm |
| `ErgoSpeed.ProtocolProbe` | Strumento da riga di comando per leggere e registrare i pacchetti grezzi del sensore. Serve per ricostruire il protocollo. | HidSharp |
| `ErgoSpeed.Tests` | Test automatici. | xUnit |

Come si parlano i moduli:
- **Interfaccia comune del sensore.** `ErgoSpeed.Device` espone un'interfaccia `ISensore`, con avvio, arresto, flusso di campioni `(tempo s, posizione mm)` ed eventi di stato. Il sensore vero e quello simulato la implementano entrambi, così l'interfaccia grafica e i test non sanno quale stanno usando.
- **Analisi senza effetti esterni.** `ErgoSpeed.Analysis` riceve campioni e restituisce ripetizioni e misure, senza accedere a file, USB o interfaccia.

**Licenze.**

| Componente | Licenza |
|---|---|
| HidSharp | Apache 2.0 |
| ScottPlot | MIT |
| ClosedXML | MIT |
| CommunityToolkit.Mvvm | MIT |
| QuestPDF | Community, gratuita sotto 1 milione di dollari di fatturato annuo. Da verificare se il programma verrà venduto. |

## 5. Sensore e protocollo

### 5.1 Cosa si sa già

- **Identità USB:** HID definito dal fornitore, VID `0x0461`, PID `0x0020`.
- **Libreria usata dal vecchio programma:** `mcHID.dll`. Il programma invia una stringa al sensore prima dell'acquisizione (le funzioni si chiamano `HID_invia_stringa` e "start acquisizione") e ha anche un collegamento alternativo via porta seriale.
- **Formato dei dati registrati.** La registrazione grezza ha un campione per ogni millimetro di spostamento, con tempo, posizione, velocità e intervallo `dt`. Quando il filo è fermo arrivano comunque campioni periodici (circa uno ogni 0,22 s) con velocità zero. Una posizione più alta significa filo più estratto, cioè bilanciere più in alto.

### 5.2 Come si ricostruisce il protocollo (prima attività del progetto)

1. **Ascolto senza comandi.** Con il vecchio programma chiuso, `ErgoSpeed.ProtocolProbe` apre il sensore, mostra le caratteristiche dei report HID e registra in un file tutti i pacchetti ricevuti mentre si muove il filo.
2. **Cattura del comando di avvio.** Se il sensore non invia nulla senza un comando, si cattura cosa invia il vecchio programma, con USBPcap e Wireshark mentre il vecchio programma acquisisce. Se non basta, si analizza l'eseguibile per estrarre la stringa di avvio. L'analisi lavora su una copia dell'eseguibile, mai sull'originale.
3. **Decodifica.** Si scrive il decodificatore in `ErgoSpeed.Device`, con test sui pacchetti catturati.
4. **Verifica.** Lo stesso movimento viene registrato con il vecchio e con il nuovo programma. Ampiezza e numero di campioni devono coincidere entro ±2 mm.

Se il passo 2 non porta a un risultato, il progetto si ferma e se ne riparla prima di continuare con le altre parti.

### 5.3 Collegamento

- **Ricerca:** il sensore si cerca all'avvio e poi ogni 2 secondi finché non viene trovato.
- **Scollegamento durante una serie:** la serie viene chiusa come "interrotta", i dati raccolti fino a quel momento vengono salvati, il programma riprova a collegarsi da solo e la barra di stato lo mostra in rosso.
- **Pacchetti non validi:** vengono scartati e annotati nel log (`%LOCALAPPDATA%\ErgoSpeedNext\log\`), senza fermare il programma.
- **Sensore simulato:** rilegge un file di registrazione (nel formato del vecchio programma o in quello nuovo) alla velocità reale oppure accelerata. Si attiva dalle impostazioni o con l'opzione `--simulatore <file>` all'avvio.

## 6. Elaborazione del segnale

- **Ingresso:** campioni `(t, p)` con tempi irregolari, uno per millimetro, più i campioni periodici da fermo.
- **Velocità dal vivo:** differenza centrata su ±2 campioni, seguita da una media mobile su 20 ms. Serve per la traccia mostrata durante la serie.
- **Velocità e accelerazione per le misure:** a fine ripetizione il segmento viene ricampionato a 1 kHz per interpolazione lineare, poi filtrato con un Butterworth del 4° ordine a 10 Hz applicato in avanti e all'indietro (fase zero). Velocità e accelerazione si ottengono come derivate del segnale filtrato.
- **Rianalisi:** i campioni grezzi di ogni serie sono sempre salvati, quindi le misure si possono ricalcolare quando cambia l'algoritmo.

## 7. Rilevamento delle ripetizioni

È una macchina a stati sulla posizione filtrata: fermo → fase concentrica → fase eccentrica → fermo. Una sosta fino a 0,5 s a metà discesa non divide la discesa; una sosta all'altezza di partenza sì (in piedi, per esempio dopo un salto). Negli esercizi che iniziano in discesa le salite prima della prima discesa non sono ripetizioni (l'atleta si alza o stacca il bilanciere). Negli altri la prima salita non conta se la successiva comincia dopo almeno 1 s ancora oltre metà della sua altezza (nelle trazioni, la salita da terra alla sbarra). Durante la serie queste salite si vedono nella traccia con una fascia e la scritta "non conta"; negli esercizi che iniziano in salita la prima ripetizione è "provvisoria", in grigio, finché non si torna giù.

- **Verso.** Ogni esercizio dice se la fase concentrica corrisponde a un aumento o a una diminuzione della posizione. Il valore predefinito è "aumento".
- **Inizio di una fase.** Una fase inizia nel primo istante in cui la velocità supera 0,05 m/s nel verso della fase. Le attese e le pause, in cui la velocità è sotto soglia, non entrano nella fase.
- **Fine di una fase.** Una fase finisce quando la velocità cambia segno oppure resta sotto 0,05 m/s per più di 100 ms. Durante l'acquisizione dal vivo, una fase che termina a meno di 100 ms dall'ultimo dato non è ancora considerata chiusa.
- **Salti (1.0.14, 20 dicembre 2026, su richiesta dell'utente).** La salita finisce allo stacco, cioè alla fine della fase propulsiva (primo istante dopo il picco di velocità con a < −g): in volo non si spinge più. È un salto se il punto più alto sta almeno 100 mm oltre la posizione iniziale e la velocità allo stacco è almeno 1 m/s. Cambiano durata, spostamento e V media concentrica (che diventa uguale all'MPV) e la percentuale propulsiva è 100; MPV, picchi e spostamento oltre la posizione iniziale (fino al punto più alto) restano uguali. La migrazione 10 ricalcola le serie con campioni.
- **Validità.** Una fase conta solo se lo spostamento è almeno quello minimo (predefinito 100 mm, modificabile per esercizio) e la durata è almeno 0,15 s.
- **Ripetizione.** Una ripetizione è una fase concentrica valida, abbinata alla fase eccentrica valida vicina: quella che la precede negli esercizi che iniziano scendendo, come lo squat, e quella che la segue negli altri. Il comportamento si sceglie per esercizio: "inizia con eccentrica" o "inizia con concentrica".
- **Correzione manuale.** L'allenatore può escludere una ripetizione o annullare l'ultima. Le ripetizioni escluse restano salvate ma non entrano nei calcoli.

## 8. Misure di ogni ripetizione

Per ogni fase, concentrica ed eccentrica:

| Misura | Unità |
|---|---|
| Spostamento (nel codice e in archivio: ampiezza) | mm |
| Durata | s |
| Velocità media | m/s |
| Velocità di picco | m/s |
| Tempo dall'inizio della fase al picco | s |
| Posizione del picco rispetto all'inizio della fase | mm |

Solo per la fase concentrica:

| Misura | Definizione |
|---|---|
| Fase propulsiva | Dall'inizio della fase concentrica al primo istante, dopo il picco di velocità, in cui l'accelerazione scende sotto −9,81 m/s². Se non succede mai, la fase propulsiva è tutta la concentrica. |
| Durata propulsiva | Durata della fase propulsiva, in s. |
| Percentuale propulsiva | Durata propulsiva divisa per la durata concentrica, in %. |
| MPV | Velocità media sulla fase propulsiva, in m/s. |
| Forza media propulsiva | N (vedi §11). |
| Potenza media e di picco | W, calcolate come forza × velocità istante per istante sulla fase propulsiva. |

**Fase eccentrica (aggiunta dell'8 dicembre 2026).** Le misure della fase eccentrica si mostrano al pari di quelle concentriche:
- nell'allenamento dal vivo, sotto il numero grande, la discesa dell'ultima ripetizione (durata e velocità media);
- nelle tabelle delle ripetizioni (dal vivo e nello storico): durata, velocità media, velocità di picco e rapporto tra durata eccentrica e concentrica;
- nel grafico a barre dello storico, accanto alla metrica concentrica;
- nei report e nelle esportazioni (§14).

Una ripetizione senza fase eccentrica (per esempio l'ultima di un esercizio che inizia con la concentrica, o una serie importata da un riepilogo) mostra "–".

**Metriche estese (decisioni del 9 dicembre 2026, piano 8).**

- **Elenco unico.** Tutte le metriche (di ripetizione e di profilo) stanno in un solo elenco nel codice. Per ognuna l'elenco dà:
  - identificativo, nome, unità e gruppo;
  - spiegazione in parole semplici e formula;
  - dove compare;
  - una nota di affidabilità;
  - come leggerne il valore.

  Colonne dello Storico, Excel, CSV, tabelle e glossari dei PDF e pagina "Guida alle metriche" (§13) si costruiscono da lì, così nomi e spiegazioni non possono divergere.
- **Definizioni comuni.**
  - **Fase:** salita (concentrica) o discesa (eccentrica), con i confini già trovati (§7).
  - **Grandezze nel verso della fase:** velocità `v` e accelerazione `a`.
  - **Massa spostata:** `m = carico + quota × massa corporea` (§11).
  - **Forza:** `F = m · (a + g)`, con `a` nel verso della salita anche durante la discesa: è la forza con cui l'atleta sostiene il carico.
  - **Potenza:** `P = F · v`. In discesa è la potenza di frenata, mostrata come valore positivo.
  - **Spazio:** distanza percorsa dall'inizio della fase, in mm.
  - **Tempo:** tempo trascorso dall'inizio della fase, in s.
- **Per ogni fase, salita e discesa.** Le misure in grassetto sono nuove; le altre esistono già.

| Gruppo | Metriche | Definizione |
|---|---|---|
| Velocità | media, picco, tempo al picco, spazio al picco | come sopra; tempo e spazio al picco erano già calcolati ma non mostrati |
| Accelerazione | **massima, tempo alla massima, spazio alla massima** | massima = valore più alto di `a` nella fase, nel verso della fase (in discesa verso il basso) |
| Forza | **massima, tempo alla massima, spazio alla massima** | su tutta la fase; in discesa è la frenata |
| Potenza | **massima, tempo alla massima, spazio alla massima** | su tutta la fase; in discesa è la potenza di frenata |

- **Solo salita.**
  - Restano: fase propulsiva, durata e percentuale propulsiva, MPV, forza media propulsiva, potenza media propulsiva.
  - **Nuova: RFD (N/s)** = (forza massima − forza all'inizio della fase) ÷ tempo alla forza massima.
  - **RFD di frenata (N/s)** = (forza massima dopo la minima − forza minima della discesa) ÷ tempo tra le due. Dalla 1.0.14 vuota se la forza massima non arriva a 1,2 volte il peso del sistema: nelle discese lente la forza oscilla intorno al peso e il valore era casuale (71, 173 e 1474 N/s in tre salti quasi uguali del 20/12).
- **Per ripetizione.**
  - Restano: rapporto Ecc./Conc., perdita.
  - **Nuove:**
    - **fase isometrica (s)**, prima "pausa tra discesa e salita": inizio della salita − fine della discesa; solo se la discesa precede la salita;
    - **tempo sotto tensione (s)** = discesa + fase isometrica + salita.
- **Relative al peso (nuove).** Forza massima e potenza massima della salita, divise per la massa corporea della sessione (N/kg, W/kg).
- **Stime dal profilo (nuove).**
  - **% 1RM stimata:** dalla retta carico-velocità dell'ultimo profilo dell'atleta per quell'esercizio, usando la metrica principale. Manca senza profilo, e fuori da 0–150%, dove la retta non vale più.
  - **Ripetizioni rimaste stimate:** (velocità della ripetizione − MVT) ÷ calo medio per ripetizione nella serie fino a quella ripetizione. Si mostra solo dalla terza ripetizione valida in poi e non sotto 0. È una stima grezza e la Guida lo dice.
- **Doppioni e nomi.**
  - Nello Storico e nella tabella di Allenamento sparisce la colonna "Metrica", che ripeteva MPV o V media. Le colonne della tabella di Allenamento usano i nomi della Guida.
  - Tolte perché, verificato sui dati veri, ripetono informazioni già presenti (salita e discesa partono e finiscono da fermo):
    - forza media della fase = peso del carico (`m · g`);
    - lavoro = peso × ampiezza;
    - potenza media della fase = peso × V media;
    - impulso = peso × durata;
    - potenza di picco di spinta = potenza massima della salita;
    - media di accelerazione = V picco ÷ tempo al picco.
    Restano solo in archivio (colonne della migrazione 5), non si mostrano.
  - "Potenza" diventa "Potenza media di spinta".
  - Revisione del 17 dicembre 2026, su richiesta dell'utente. Ricalcolo indipendente di 151 ripetizioni: calcoli esatti, ma in quasi metà delle ripetizioni MPV = V media, perché la salita non frena mai oltre −g (non dipende dal filtro: succede anche con taglio a 20 Hz). Tolte:
    - V media della salita nelle serie con metrica principale MPV, e MPV in quelle con V media: si mostra una sola velocità, quella principale della serie;
    - durata propulsiva = percentuale propulsiva × durata (al suo posto la percentuale, anche in Allenamento e nel PDF);
    - forza media di spinta = peso del sistema quando la spinta è tutta la salita (resta usata nel profilo forza-velocità);
    - accelerazione massima della salita con il suo tempo e spazio = forza massima ÷ massa − g, stesso istante;
    - ampiezza della discesa = V media × durata della discesa (rimessa lo stesso giorno, vedi sotto).
    In Allenamento c'è la colonna "Spazio al picco di V". La Guida ha il gruppo "Come si misura" e una spiegazione estesa per ogni voce. In archivio non cambia niente.
  - Nomi (17 dicembre 2026, su richiesta dell'utente): "Ampiezza" diventa "Spostamento concentrico" e torna la colonna "Spostamento eccentrico" (Storico, PDF, CSV, Excel). Le metriche misurate in entrambe le fasi dicono la fase nel nome ("Durata concentrica", "V media eccentrica"); sparisce il prefisso "Ecc.". Nelle impostazioni: "Spostamento minimo per contare la ripetizione". Id e colonne dell'archivio non cambiano.
  - Spostamenti dalla posizione iniziale (19 dicembre 2026, su richiesta dell'utente), per confrontare la profondità anche tra squat e salti. Posizione iniziale = inizio della prima discesa della serie. "Spostamento eccentrico dalla posizione iniziale" va da lì al punto più basso; "Spostamento eccentrico totale" è tutta la fase (il vecchio "Spostamento eccentrico"); "parziale" = totale − iniziale, cioè quanto la discesa comincia più in alto per la salita precedente; "Spostamento concentrico oltre la posizione iniziale" è lo stesso per la salita della ripetizione (punte o salto). Negative se la salita è incompleta; vuote negli esercizi che iniziano in salita e nelle serie importate da riepilogo. Migrazione 8: le serie con campioni si ricalcolano all'avvio. Il riconoscimento automatico del salto (fase di volo) è rimandato.
  - Dopo la prova sulla serie mista squat/salti del 19 dicembre 2026 (1.0.13, migrazione 9): la discesa, totale e dalla posizione iniziale, si misura fino al punto più basso prima della salita. L'atterraggio ammortizzato dopo un salto singolo non è una ripetizione; si riconosce perché la discesa comincia oltre 100 mm sopra la posizione iniziale, arriva a meno del 60% della profondità mediana delle ripetizioni precedenti e la salita non è un altro salto; nella traccia dal vivo è segnato "atterraggio". Le ripetizioni già salvate non si tolgono. Nei profili salti e squat restano insieme: si parte da carico 0 alla massima velocità, quindi ai carichi leggeri si salta.
  - Metriche poco affidabili con un encoder a filo (1.0.15, 20 dicembre 2026, su richiesta dell'utente). Tolte da schermate, report, esportazioni e Guida 14 metriche: RFD e RFD di frenata; accelerazione massima della discesa con tempo e spazio; tempo e spazio alla forza massima e alla potenza massima, in salita e in discesa; tempo al picco di velocità della discesa.
    - Motivo: vengono dalla derivata seconda o dall'istante di un massimo, che salta da un picco all'altro. Su 31 ripetizioni vere, passando il filtro da 10 a 8, 12 e 15 Hz, velocità, durate e spostamenti cambiano di solito dell'1% o meno; RFD 9% e RFD di frenata 13% (24% e 30% nel decimo peggiore), tempo alla forza massima in salita fino al 78%. In letteratura le misure forza-tempo ricavate dalla posizione hanno una variazione dal 7,7 al 93,6% (Hansen 2011).
    - Restano calcolate e salvate in archivio (nessuna migrazione), così si possono rimettere. Le colonne scelte in Allenamento che non esistono più si ignorano.
    - Forza, potenza massima e potenza media restano (fino alla 1.0.18), con l'avviso di non leggerle come valori assoluti nei salti (un solo encoder le sovrastima: Cormie 2007).
  - Fase isometrica (1.0.17, 20 dicembre 2026, su richiesta dell'utente): la "pausa tra discesa e salita" si chiama "Fase isometrica"; id e calcolo invariati, quindi nessuna migrazione. Verifica su 27 ripetizioni vere del 20/12: con il filtro a 8, 12 e 15 Hz cambia di pochi millesimi; con la soglia a 0,03 o 0,08 m/s invece di 0,05 lo stesso salto va da 0,027 a 0,073 s. Nel movimento continuo misura la rapidità dell'inversione (circa 2 × 0,05 m/s ÷ accelerazione in fondo), con una sosta vera misura la sosta. La Guida lo spiega e avverte di confrontarla solo con lo stesso atleta ed esercizio. Nella Guida, gruppo "Come si misura", due grafici di una ripetizione intera di squat e di salto (serie del 20/12 ore 10:37) con velocità, spostamento e forza.
  - Forza e potenza massime tolte, V media e accelerazione media (1.0.18, 23 dicembre 2026, su richiesta dell'utente).
    - Tolte da schermate, report, esportazioni e Guida forza massima e potenza massima, in salita e in discesa, e le loro versioni per kg: sono un solo istante della derivata seconda della posizione. Restano in archivio. Resta la potenza media di spinta; F0 e Pmax del profilo non cambiano. Tolti dalla Guida i grafici "Forza massima" e "Forza e potenza di frenata"; quello della potenza mostra forza e potenza media di spinta.
    - Nuova "Accelerazione media concentrica" (acc_media) = V picco ÷ tempo al picco, solo in salita, nel PDF della sessione e a scelta in Allenamento. Era già calcolata (AccelerazioneMediaMs2) ma nascosta come ricavabile; si calcola da MisureFase, quindi c'è anche nelle serie importate. Sui tracciati veri del 19 e 20/12: 5–8 m/s² nei gesti veloci, molto variabile nelle salite lente (da 0,7 a 5 m/s² con velocità simili, picco piatto); la Guida lo dice.
    - "V media concentrica" sempre visibile, anche nelle serie con l'MPV, e tra le colonne predefinite di Allenamento; l'MPV si vede ancora solo nelle serie che la usano. Calcolo invariato (media dei campioni a 1000 Hz): da spostamento ÷ durata differisce al massimo dello 0,22%, una volta su 46 al centesimo. Non si è passati a spazio ÷ tempo perché nelle salite lente MPV e V media devono restare lo stesso numero. Le colonne scelte salvate prima della 1.0.18 con "mpv" (che valeva per la velocità principale) ritrovano anche la V media; le scelte nuove sono segnate con "v2".
- **Affidabilità.** Forza e potenza vengono dalla derivata seconda della posizione filtrata (10 Hz) e sono meno precise delle velocità. La Guida lo scrive accanto a ciascuna.
- **Archivio e sessioni vecchie.**
  - Le nuove metriche si salvano come colonne della ripetizione (migrazione 5).
  - All'aggiornamento si ricalcolano per tutte le serie che hanno i campioni grezzi, ricostruendo le fasi da inizio e durata salvati. Le metriche già presenti non cambiano.
  - Le serie importate da riepilogo restano senza le nuove metriche ("–").
  - Le stime dal profilo non si salvano: si calcolano quando si mostrano, perché dipendono dal profilo più recente.
- **Dove si vedono.**
  - **Storico:** tabella delle ripetizioni con gruppi di colonne nascondibili; la scelta viene ricordata.
  - **Excel e CSV:** tutte le metriche.
  - **PDF della sessione:** le colonne principali, cioè quelle di oggi più tempo e spazio al picco di velocità e forza massima.
  - **Dal vivo:** non cambia.

**Metrica principale.** È quella mostrata in grande e usata per la perdita di velocità e per i profili. Si sceglie nelle impostazioni tra MPV e velocità media concentrica. La predefinita è MPV.

**Unità.** Le velocità si mostrano sempre in m/s con 2 decimali; le ampiezze in mm.

## 9. Perdita di velocità

- **Formula:** `perdita = (riferimento − valore della ripetizione) / riferimento`, calcolata sulla metrica principale.
- **Riferimento normale.** La velocità che il profilo carico-velocità più recente dell'atleta, per quell'esercizio, prevede al carico della serie.
- **Quando non si usa il profilo.** Si usa invece la ripetizione migliore della serie fin lì se:
  - l'atleta non ha un profilo per quell'esercizio;
  - il profilo ha R² sotto 0,9;
  - il carico è fuori dall'intervallo dei carichi misurati nel profilo;
  - il profilo è stato calcolato con una metrica diversa da quella principale attuale.
- **Quale riferimento è in uso.** La schermata dal vivo lo mostra sempre, ad esempio "rif. profilo 12/11/2026" oppure "rif. serie", e la serie lo salva.
- **Soglia.** Predefinita 10%. Si può modificare nelle impostazioni generali, e anche per singolo atleta ed esercizio.
- **Allarme.** Quando la perdita raggiunge la soglia, la ripetizione diventa rossa e parte un segnale acustico, che si può disattivare.

## 10. Profilo carico-velocità e 1RM

- **Punti.** Per ogni carico distinto di una sessione di profilo si prende la ripetizione con la metrica principale più alta.
- **Requisiti.** Servono almeno 3 carichi distinti. Il profilo si costruisce con una regressione lineare `v = a + b·carico` e se ne calcola R².
- **1RM stimato.** È il carico a cui la retta raggiunge la velocità minima dell'esercizio (MVT). Ogni esercizio ha la sua MVT, modificabile. Valori iniziali: squat 0,30 m/s, panca 0,17 m/s, stacco 0,15 m/s.
- **Avviso.** Se R² è sotto 0,9 il profilo viene mostrato con un avviso e non viene usato come riferimento per la perdita di velocità.
- **Zone.** Dal profilo si ricava una tabella "% 1RM ↔ velocità obiettivo", dal 40% al 100% a passi del 5%. Per ogni sessione si può impostare una zona obiettivo in % 1RM, che diventa un intervallo di velocità.
- **Colori della schermata dal vivo:**
  - **rosso:** la perdita di velocità ha raggiunto la soglia;
  - **giallo:** la perdita è entro 3 punti dalla soglia, oppure la velocità è fuori dalla zona obiettivo;
  - **verde:** tutti gli altri casi.

## 11. Profilo forza-velocità per esercizio

- **Dati.**
  - La massa corporea dell'atleta va inserita a ogni sessione; viene proposta l'ultima registrata.
  - Ogni esercizio ha una quota di massa corporea spostata, modificabile. Valori iniziali: squat, stacco, salti e trazioni 100%; panca 0%.
- **Forza.**
  - Massa del sistema: `m = carico + quota × massa corporea`.
  - Forza istantanea: `F(t) = m · (a(t) + 9,81)`.
  - Forza della ripetizione: media di F sulla fase propulsiva.
- **Punti.** Per ogni carico si usa la ripetizione con la MPV più alta, con la sua forza media propulsiva e la sua MPV.
- **Regressione.** Si calcola `F = F0 − (F0/V0)·v` su almeno 3 carichi. Risultati:
  - F0 in N e in N/kg di massa corporea;
  - V0 in m/s;
  - potenza massima Pmax = F0·V0/4, in W e W/kg;
  - pendenza Sfv = −F0/V0;
  - carico ottimale per Pmax, cioè quello a cui la velocità prevista è V0/2;
  - R², con avviso sotto 0,9.
- **Calcolo comune.** Gli stessi dati di una sessione di profilo producono sia il profilo carico-velocità sia quello forza-velocità.
- **Confronti.** Lo stesso atleta su esercizi diversi (F0, V0 e Pmax in N/kg affiancati) e nel tempo (profili sovrapposti con data).
- **Panca e altri esercizi con quota zero.** La forza dipende solo dal carico esterno. È corretto, ma va scritto nel report.
- **Curve della potenza (aggiunta dell'8 dicembre 2026).** Dal profilo forza-velocità si ricavano due curve, mostrate nella schermata Profili e nel report per atleta:
  - **potenza-velocità:** `P(v) = F0·v − (F0/V0)·v²`, da 0 a V0, con il massimo Pmax a V0/2;
  - **carico-potenza:** per ogni carico la velocità prevista dalla retta carico-velocità dei punti del profilo e la forza prevista a quella velocità, `P = F(v)·v`; il massimo cade al carico ottimale;
  - in entrambe, i punti misurati come forza media propulsiva × MPV della ripetizione usata per quel carico.

## 12. Dati

Il database SQLite si trova in `%LOCALAPPDATA%\ErgoSpeedNext\ergospeed.db`. A ogni avvio, se l'ultimo backup ha più di un giorno, se ne crea uno nuovo in `backup\` e si tengono gli ultimi 10.

| Tabella | Contenuto |
|---|---|
| `Atleta` | nome, cognome, squadra, data di nascita (facoltativa), note |
| `MassaCorporea` | atleta, data, kg |
| `Esercizio` | nome; verso concentrico; inizia con eccentrica o concentrica; quota di massa corporea; MVT; ampiezza minima; soglia di perdita (facoltativa) |
| `SogliaAtletaEsercizio` | eventuale soglia di perdita per la coppia atleta-esercizio |
| `ObiettivoProfondita` | eventuale obiettivo di spostamento eccentrico (mm) per la coppia atleta-esercizio (migrazione 7) |
| `Sessione` | atleta, data e ora, massa corporea usata, tipo (allenamento o profilo), zona obiettivo, note |
| `Serie` | sessione, esercizio, carico in kg, ordine, stato (completa o interrotta), riferimento usato (profilo con id, oppure serie), soglia usata |
| `CampioniSerie` | serie, campioni grezzi compressi (blob), versione del formato |
| `Ripetizione` | serie, numero, esclusa sì/no, tutte le misure del §8 per le due fasi, perdita di velocità |
| `ProfiloCaricoVelocita` | atleta, esercizio, data, sessione di origine, metrica usata (MPV o velocità media), a, b, R², MVT, 1RM, punti usati |
| `ProfiloForzaVelocita` | atleta, esercizio, data, sessione di origine, F0, V0, Pmax, Sfv, carico ottimale, R², punti usati |
| `Impostazioni` | chiave, valore |

Ogni serie viene salvata con tutte le sue ripetizioni e i campioni in un'unica transazione, così un crash non lascia una serie salvata a metà.

## 13. Interfaccia

**Stile generale.**
- WPF con tema scuro, un solo colore di accento e numeri grandi leggibili a 3–4 metri.
- Si usa con mouse o touch: i pulsanti principali sono alti almeno 48 px.
- Barra laterale con 5 voci; barra di stato in basso con lo stato del sensore.
- Barra spaziatrice: avvia o ferma la serie. Ctrl+Z: annulla l'ultima ripetizione.

**Schermate.**
1. **Atleti.** Elenco con ricerca e filtro per squadra. Cliccando un atleta si apre la sua scheda: dati, massa corporea, ultime sessioni, 1RM stimato e indicatori forza-velocità per esercizio, con l'andamento nel tempo.
2. **Allenamento dal vivo.**
   - In alto: atleta, esercizio, carico, numero di serie e stato del sensore.
   - Layout del 17 dicembre 2026, su richiesta dell'utente: quattro righe a tutta larghezza (display, grafico delle ripetizioni, posizione e velocità, tabella). Durante la serie i campi di preparazione sono nascosti; display e grafici riempiono la parte visibile e la tabella si raggiunge scorrendo (scegliendo una ripetizione dai grafici, a serie finita, la pagina scende da sola). I messaggi e "Annulla ultima" sono nella riga in alto. Avvia/Ferma sta in alto al centro e Azzera posizione alla sua destra. I campi di preparazione stanno su una riga; "Sessione di profilo" è nella riga in alto; "Nuovo atleta…" apre la sezione Atleti e al ritorno l'atleta creato è già scelto. La ripetizione scelta (tabella o grafici) è evidenziata dappertutto e la sua riga scorre in vista, anche nello Storico. Le cornici di pulsanti, caselle e tendine si ridefiniscono in Tema.xaml per tutte le schermate.
   - **Due display affiancati.** Velocità: la metrica principale dell'ultima ripetizione, colorata secondo il §10, con numero di ripetizione, perdita e riferimento; accanto, dal 19 dicembre 2026 su richiesta dell'utente, velocità max, tempo e spazio alla velocità max (salita) e spostamento eccentrico dalla posizione iniziale della stessa ripetizione (totale negli esercizi che iniziano in salita). Posizione: dal vivo rispetto allo zero (0 alla partenza, negativa sotto), con accanto all'obiettivo il punto più lontano dell'ultima ripetizione. Lo zero è dove comincia la prima ripetizione (l'ultima sosta prima di partire); "Azzera posizione" lo rifà durante la serie e vale anche per la traccia.
   - **Obiettivo di profondità** (facoltativo, in mm, salvato per atleta ed esercizio): il display diventa verde quando è raggiunto, con 2 mm di tolleranza.
   - **Grafico delle ripetizioni:** velocità principale con la linea della soglia, oppure velocità max, tempo o spazio alla velocità max, spostamento o durata delle due fasi; la MPV è una voce a parte quando la metrica principale è la velocità media. I colori della perdita valgono solo per la velocità.
   - **Posizione e velocità:** ultimi 6 secondi con i numeri delle ripetizioni; dopo 2 s senza movimento, e a serie finita, mostra dalla prima all'ultima ripetizione, senza le attese prima e dopo (così anche nello Storico), e riparte al movimento successivo. L'acquisizione non si ferma mai.
   - **Tabella:** 8 metriche fondamentali; con "Colonne…" si aggiungono o tolgono tutte quelle dell'elenco unico. Le scelte vengono ricordate.
   - Pulsanti: Avvia/Ferma serie, Azzera posizione, Annulla ultima ripetizione.
   - Quando la serie finisce viene salvata da sola. Per la serie successiva basta cambiare il carico; esercizio e atleta restano.
3. **Profili.** Si scelgono atleta ed esercizio. Mostra il grafico carico-velocità (retta, punti, MVT, 1RM, R², tabella delle zone) e quello forza-velocità (retta, F0, V0, Pmax, R²). Permette il confronto tra esercizi e nel tempo, e di creare un profilo da una sessione esistente.
4. **Storico e report.** Sessioni filtrabili per atleta, esercizio e periodo. Pulsanti di esportazione e di importazione dei vecchi CSV.
   - **Disposizione del 17 dicembre 2026, su richiesta dell'utente:** a sinistra l'elenco delle sessioni con "Confronta nel tempo…" e l'Excel dell'elenco; a destra la sessione scelta (all'inizio la più recente): dati, note, serie, i due grafici affiancati e la tabella delle ripetizioni, con le stesse colonne fondamentali di Allenamento e "Colonne…" per cambiarle. "Salva note" compare solo se le note sono cambiate; Excel e CSV stanno nel menu "Esporta".
   - **Confronto nel tempo:** due o più sessioni dello stesso atleta, scelte con le spunte (all'apertura quella aperta e le precedenti, fino a 10), un esercizio e una misura alla volta (velocità principale, V picco, potenza, spostamenti, V media eccentrica, durate, numero di ripetizioni). Il grafico ha le sessioni in ordine di data e una linea per carico (al massimo 8, i carichi più usati; tutti in tabella); la tabella ha una riga per sessione, una colonna per carico e la variazione dalla prima all'ultima sessione.
5. **Impostazioni.**
   - Sensore: stato, prova, simulatore.
   - Rilevamento delle ripetizioni: soglie del §7.
   - Valori predefiniti: metrica principale e soglia di perdita.
   - Libreria esercizi: tutti i parametri per esercizio.
   - Segnale acustico, backup e cartella dei dati.
6. **Guida alle metriche** (piano 8). Voce del menu dopo Impostazioni. Dalla 1.0.14 ogni gruppo mostra i grafici delle sue metriche (ripetizioni vere, fasi colorate, calcolo scritto) e ogni metrica di ripetizione un esempio con gli stessi numeri, nella schermata e nel PDF.
   - Le metriche dell'elenco unico (§8) sono divise per gruppo: Velocità, Accelerazione, Forza, Potenza, Lavoro e impulso, Spinta, Ripetizione, Relative al peso, Stime, Profili.
   - Il gruppo Profili contiene 1RM, MVT, R², F0, V0, Pmax, Sfv, carico ottimale e zone.
   - Per ogni metrica: nome e unità, cosa significa, come si calcola, dove compare e la nota di affidabilità.
   - In alto una casella di ricerca; il pulsante "Salva in PDF" stampa la guida da consegnare agli atleti.

## 14. Report, esportazione, importazione

- **Report PDF per sessione.** Intestazione con atleta, data, massa corporea ed esercizi; per ogni serie la tabella delle ripetizioni (con le colonne eccentriche) e il grafico a barre; riassunto delle perdite di velocità.
- **Report PDF per atleta.** Profili carico-velocità e forza-velocità più recenti per esercizio con i grafici (comprese le curve carico-potenza e potenza-velocità), andamento di 1RM, F0, V0 e Pmax nel tempo, e una nota sulla quota di massa corporea usata.
- **Excel.** Un file per sessione o periodo, con un foglio di ripetizioni (colonne concentriche ed eccentriche) e uno di profili.
- **CSV.** Ripetizioni di una sessione (con le colonne eccentriche), con separatore `;` e virgola decimale (formato italiano), più i campioni grezzi di una serie.
- **Ordine delle colonne delle ripetizioni (1.0.16, 20 dicembre 2026, su richiesta dell'utente).** In CSV ed Excel, dopo le colonne di identità, prima tutte le metriche concentriche, poi tutte le eccentriche, infine quelle dell'intera ripetizione (Ecc./Conc., fase isometrica, tempo sotto tensione, perdita, % 1RM stimata, ripetizioni rimaste). Dentro ogni blocco resta l'ordine dell'elenco unico; Storico, Allenamento e Guida non cambiano.
- **Decisioni del 9 dicembre 2026 sui report.**
  - **Lettori:** i PDF servono sia all'atleta sia all'allenatore. Per questo si apre con un riassunto leggibile (numeri chiave, grafici grandi) e si chiude con le tabelle complete e una breve spiegazione dei termini.
  - **Excel per periodo:** contiene le sessioni che corrispondono ai filtri dello Storico (atleta, esercizio, dal–al), senza il limite di 500 dell'elenco. Se è scelto un esercizio, entrano solo le sue serie.
  - **Licenza:** il programma è per uso personale, quindi si usa QuestPDF con la licenza Community.
  - **Valori mancanti:** nei PDF si scrive "–"; nei CSV e in Excel la cella resta vuota.
  - **Grafici di profilo (chiusura del piano 7).** Sia il PDF della sessione sia un nuovo pulsante "Report PDF del profilo" nella schermata Profili mostrano la sezione completa del profilo. La sezione contiene i numeri chiave, i quattro grafici (carico-velocità, forza-velocità, carico-potenza, potenza-velocità), le zone e la nota sulla quota di massa corporea. Nel PDF della sessione compare in fondo quando da quella sessione è stato creato un profilo. È la stessa sezione del PDF dell'atleta.
- **Importazione dei vecchi CSV di ErgoSpeed.**
  - Il file grezzo (intestazione `Ergo01;`, colonne Tempo, Posizione, Velocità, dt, codifica Windows-1252) diventa una serie: l'utente sceglie atleta, esercizio e carico, e la serie viene rianalizzata con il nuovo algoritmo.
  - Il file di riepilogo (intestazione `Nome;Esercizio;Carico;N°Rip;...`) si importa solo come storico, con le misure del vecchio programma marcate "importato" e non ricalcolate.
  - I file originali vengono solo letti, mai modificati.

## 15. Test e criteri di accettazione

**Test automatici (xUnit) in `ErgoSpeed.Tests`.** I dati di prova si copiano da `ergospeed_2023\prova\matteo\` in `ErgoSpeed.Tests\Dati\`.

| Area | Verifica |
|---|---|
| Elaborazione del segnale | Su segnali sintetici (moto sinusoidale con ampiezza e periodo noti) la velocità di picco calcolata è entro ±2% del valore teorico. |
| Rilevamento delle ripetizioni | Sui segnali sintetici trova il numero esatto di ripetizioni. Con un disturbo di 5 mm e 0,1 s non conta ripetizioni fasulle. Le pause iniziali non entrano nelle fasi. |
| Registrazione del 2/11/2024 | Trova esattamente 5 ripetizioni concentriche. L'ampiezza di ciascuna è entro ±20 mm del riepilogo del vecchio programma (654, 681, 681, 714, 679 mm). La velocità media è entro ±15% del riepilogo (1,273, 1,108, 1,368, 1,296, 1,273 m/s). Le differenze maggiori vanno analizzate, non nascoste. |
| Fase propulsiva | Su un segnale sintetico con frenata nota, la durata propulsiva è entro ±15 ms. Il filtro a 10 Hz smussa l'accelerazione e sposta di circa 12 ms l'istante in cui scende sotto −g: il prototipo lo ha misurato. |
| Profilo carico-velocità | Su punti generati da una retta nota, a, b e 1RM sono ricostruiti entro ±1%. Con meno di 3 carichi il profilo viene rifiutato. |
| Profilo forza-velocità | Su punti generati da F0 e V0 noti, F0, V0 e Pmax sono ricostruiti entro ±1%. |
| Perdita di velocità | Riferimento dal profilo quando è valido. Ripiego sulla serie nei quattro casi del §9. Soglia e colori corretti. |
| Dati | Ogni serie è salvata tutta o per niente. Le migrazioni funzionano. L'importazione dei CSV gestisce la codifica Windows-1252. |
| Protocollo | Il decodificatore funziona sui pacchetti catturati. |

**Prova con il sensore vero (lista di controllo manuale).**
- Il sensore viene trovato.
- Scollegarlo e ricollegarlo durante una serie non fa perdere dati.
- Su 3 serie di squat, ampiezza e velocità sono confrontate con il vecchio programma sugli stessi movimenti.
- Il segnale acustico funziona.
- Il programma si installa e parte su un Windows 11 pulito.

## 16. Ordine di realizzazione

1. Protocollo: `ProtocolProbe`, decodificatore, `ISensore` con sensore vero e simulato.
2. Analisi: elaborazione del segnale, ripetizioni, misure, con i test.
3. Schermata dal vivo con salvataggio delle serie.
4. Archivio atleti e storico, importazione dei vecchi CSV.
5. Profili carico-velocità e forza-velocità, perdita di velocità rispetto al profilo, zone.
6. Fase eccentrica, curve della potenza, confronto tra sessioni.
7. Report ed esportazioni.
8. Metriche estese, elenco unico delle metriche e pagina "Guida alle metriche" (decisioni del 9 dicembre 2026).
9. Installer: pubblicazione con runtime incluso e Inno Setup, installazione per utente senza diritti di amministratore se possibile.

## 17. Fuori da questa versione

- Confronto con il profilo forza-velocità ottimale dei salti (metodo Samozino), che richiede la distanza di spinta.
- Collegamento del sensore via porta seriale. Il vecchio programma lo supporta, ma il sensore in uso è USB.
- Sincronizzazione in cloud, uso su più PC e app per tablet.
- Più sensori contemporaneamente.
- Cronometro e calcolatrice del vecchio programma: il cronometro dei recuperi può tornare più avanti, se serve.

## 18. Valori predefiniti

| Parametro | Valore | Modificabile |
|---|---|---|
| Soglia di perdita di velocità | 10% | globale, per esercizio, per atleta-esercizio |
| Metrica principale | MPV | sì (MPV oppure velocità media concentrica) |
| Ampiezza minima di una fase | 100 mm | per esercizio |
| Durata minima di una fase | 0,15 s | sì |
| Soglia di velocità per il movimento | 0,05 m/s | sì |
| Fermo per fine fase | 100 ms | sì |
| R² minimo dei profili | 0,9 | sì |
| Carichi minimi per un profilo | 3 | no |
| MVT | squat 0,30, panca 0,17, stacco 0,15 m/s | per esercizio |
| Quota di massa corporea | squat, stacco, salti e trazioni 100%, panca 0% | per esercizio |
| Filtro per le misure | Butterworth 4° ordine, 10 Hz, fase zero, ricampionamento a 1 kHz | no (costante nel codice) |
| Backup | giornaliero, ultimi 10 | sì |

## 19. Rischi

- **Protocollo USB.** È il rischio principale: senza la stringa di avvio non c'è acquisizione. Si affronta per primo (§5.2) e c'è un punto di decisione se fallisce.
- **Tempi dei campioni.** Nella colonna `dt` del vecchio formato il segno indica il verso del movimento: è negativo quando il filo rientra. Le misure usano solo tempo e posizione.
- **Precisione delle derivate.** Accelerazione e forza dipendono dal filtro. Il taglio a 10 Hz è la scelta iniziale e va verificato sui dati reali, controllando che la fase propulsiva non risulti troncata.
- **Valori predefiniti di MVT e quota di massa corporea.** Sono valori di riferimento generici. L'allenatore deve poterli adattare: per questo sono modificabili per esercizio.
