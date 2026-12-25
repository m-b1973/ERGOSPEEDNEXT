using System.Globalization;

namespace ErgoSpeed.Analysis.Metriche;

/// <summary>Fonte citata nella Guida: il numero è quello tra parentesi quadre nei testi.</summary>
public sealed record FonteGuida(int Numero, string Testo)
{
    public string Citazione => $"[{Numero}] {Testo}";
}

/// <summary>Una scelta di metodo del programma: spiegazione, grafici, vantaggi, svantaggi e decisione presa.</summary>
public sealed record CapitoloGuida(string Titolo, string Testo, IReadOnlyList<FiguraGuida> Figure, IReadOnlyList<string> Pro,
    IReadOnlyList<string> Contro, string Scelta);

/// <summary>
/// Parte della Guida su filtri e scelte di metodo. I numeri «nelle nostre prove» vengono da script/filtri in revisione-metriche:
/// se si cambiano i calcoli del segnale vanno rifatti grafici e testi insieme.
/// </summary>
public static class CapitoliGuida
{
    public const string Titolo = "Filtri e scelte di metodo";

    public const string Introduzione =
        "Qui è spiegato come il programma ricava i numeri dal filo, con i vantaggi e gli svantaggi di ogni scelta. I numeri tra " +
        "parentesi quadre rimandano alla bibliografia in fondo. Dove si legge «nelle nostre prove» i dati sono i nostri: 19 " +
        "ripetizioni senza carico, 32 squat veri da 35 a 65 kg e simulazioni costruite con i loro disturbi. Sono poche prove, " +
        "senza uno strumento di riferimento: aiutano a scegliere, non sono una validazione scientifica.";

    private static FiguraGuida Fig(string nome, string titolo) => new(nome, titolo, []);

    public static IReadOnlyList<CapitoloGuida> Tutti { get; } =
    [
        new("Dal filo a un tempo regolare",
            "Il sensore dà un campione a ogni millimetro di filo, con il suo istante. I millimetri sono regolari, i tempi no: a 0,05 m/s " +
            "passa un campione ogni 20 ms, a 2 m/s uno ogni 0,5 ms. È un campionamento non uniforme [3], mentre un filtro digitale " +
            "in Hz vuole valori a intervalli di tempo uguali. Per questo il programma unisce i campioni con segmenti e legge la " +
            "posizione 1000 volte al secondo.\n" +
            "Il teorema del campionamento [2] dice che un segnale si ricostruisce se si campiona a più del doppio della sua " +
            "frequenza più alta. In salti, squat e panca, 25 campioni al secondo bastano a ricostruire oltre il 99,9% del segnale di " +
            "velocità [12]: nella parte veloce il nostro sensore ne ha molti di più.",
            [Fig("filtri_campionamento", "Dai millimetri al tempo regolare")],
            ["Permette di usare filtri con proprietà note e di calcolare velocità e accelerazione a passo costante.",
             "Nella parte veloce i campioni veri sono fittissimi: si perde pochissimo."],
            ["Non aggiunge informazione: 1000 valori al secondo non sono 1000 misure.",
             "Quasi da fermo, tra un millimetro e l'altro, si suppone una velocità costante: l'inizio della salita è il punto più incerto, con qualunque filtro."],
            "Ricampionamento a 1000 valori al secondo."),

        new("I limiti dell'encoder a filo: dentro il sensore",
            "Un encoder a filo non misura la velocità: conta quanto filo esce da un tamburo. Velocità, accelerazione e forza si ricavano " +
            "dopo, e ogni piccola imprecisione della posizione si ingrandisce a ogni passaggio.\n" +
            "Risoluzione. Il nostro sensore scatta a ogni millimetro. Gli studi sugli encoder a impulsi mostrano che questi scatti " +
            "(errore di quantizzazione) vengono molto amplificati quando si derivano velocità e accelerazione [22]. Un rimedio è " +
            "registrare l'istante preciso di ogni scatto [21, 22], ed è quello che fa il nostro: il suo orologio conta 12 milioni di " +
            "impulsi al secondo, quindi il tempo non è il punto debole. Lo è la regolarità dei millimetri: anche con gli istanti " +
            "registrati, le imperfezioni dell'encoder disturbano velocità e accelerazione [22].\n" +
            "Meccanica. Un costruttore di sensori a filo elenca le cause: tamburo non perfettamente rotondo, assi e cuscinetti " +
            "eccentrici, diametro del filo variabile. L'errore si ripete a ogni giro del tamburo e di solito non si riesce a " +
            "compensare [23]. Nei nostri squat con carico c'è un'ondulazione che si ripete ogni 6,9 mm di filo, a qualunque velocità: " +
            "è quasi certamente un difetto di questo tipo, anche se non sappiamo da quale pezzo venga. Nelle prove senza carico, " +
            "registrate con un altro sensore dello stesso modello, non c'è: ogni esemplare ha i suoi piccoli difetti.\n" +
            "È un errore di soli 7 millesimi di millimetro. A 1,5 m/s, però, senza filtro diventa una falsa accelerazione di 13 m/s², " +
            "più della gravità. La media su 5 mm ne lascia un terzo; il 10 Hz la toglie, perché a quella velocità l'ondulazione passa " +
            "217 volte al secondo.",
            [Fig("encoder_ondulazione", "Un difetto di millesimi di millimetro")],
            ["Lo spostamento è molto affidabile: un millimetro su uno squat di 500 mm è lo 0,2%.",
             "Il filtro a 10 Hz elimina quasi del tutto questi difetti quando il movimento è veloce."],
            ["Quasi da fermo il filtro aiuta poco: sotto circa 0,07 m/s l'ondulazione passa meno di 10 volte al secondo e sembra movimento vero.",
             "All'inversione il sensore può tardare fino a un millimetro prima di segnare il cambio di verso.",
             "Una differenza fissa del diametro del tamburo o del filo falsa tutte le misure della stessa percentuale: si scopre solo confrontando con un metro.",
             "Due sensori dello stesso modello possono non essere identici: per seguire un atleta nel tempo è meglio usare sempre lo stesso."],
            "Filtro a 10 Hz sulla posizione. Ogni tanto, e con ogni sensore, conviene tirare il filo di un metro esatto e controllare che il programma segni 1000 mm."),

        new("I limiti dell'encoder a filo: filo, aggancio e movimento",
            "Questi errori non sono rumore: nessun filtro li può togliere. Si riducono solo montando bene il sensore.\n" +
            "Filo inclinato. Il sensore misura la lunghezza del filo, non l'altezza. Se il bilanciere si sposta in avanti o indietro la " +
            "misura cambia anche senza salire: gli studi di validità lo indicano come il limite principale [29]. Con 10° di inclinazione l'errore riportato sulla " +
            "velocità verticale è dell'1,54% [29]. Può essere in più o in meno: se il movimento è verticale ma il sensore è di lato, " +
            "come nel grafico, lo spostamento risulta più corto.\n" +
            "Punto di aggancio. Con carichi alti il bilanciere si flette e può inclinarsi. In squat pesanti lo spostamento misurato alle " +
            "estremità era del 5-11% più lungo di quello alla settima vertebra cervicale; con il filo a 65 cm dal centro la differenza " +
            "era solo dell'1-1,5% [27]. Un altro studio ha trovato effetti piccoli, trascurabili in allenamento [28].\n" +
            "Il bilanciere non è l'atleta. Il filo segue un punto del bilanciere, mentre la forza a terra dipende dal baricentro di atleta " +
            "e carico. Nello squat con salto un solo sensore a filo ha sovrastimato forza e potenza di picco rispetto a pedana e " +
            "sensori insieme [25]; anche in squat e girata i valori cambiano con il metodo, e con loro il carico che sembra dare la " +
            "potenza massima [24].\n" +
            "Filo e molla. Un filo teso può vibrare e la molla che lo riavvolge tira il bilanciere verso il sensore. In un apparecchio " +
            "commerciale la tensione era di circa 1,5 N, come 150 grammi [29]: trascurabile con un bilanciere, meno con un bastone. La " +
            "vibrazione di circa 20 Hz dei nostri squat potrebbe venire dal filo o dal bilanciere: non abbiamo trovato studi che la " +
            "misurino e dai dati non si può dire quale dei due sia.",
            [Fig("encoder_angolo", "Il filo misura la sua lunghezza, non l'altezza")],
            ["Nelle revisioni degli studi i sensori a filo risultano in genere più precisi e ripetibili degli altri dispositivi portatili [30].",
             "Se il montaggio è sempre uguale l'errore resta simile, e i confronti nel tempo valgono."],
            ["Il programma non conosce l'inclinazione del filo e non la corregge.",
             "Cambiare posizione del sensore o punto di aggancio può sembrare un miglioramento o un calo.",
             "Nei movimenti con molto spostamento orizzontale la velocità verticale è meno affidabile."],
            "Sensore a terra, esattamente sotto il punto di aggancio; filo verticale a metà del movimento; aggancio sempre nello stesso " +
            "punto, all'interno dei dischi (nello studio [27] a 65 cm dal centro) e non all'estremità; carico simmetrico."),

        new("Che cosa fa un filtro",
            "La velocità è spazio ÷ tempo. Vicino al picco un millimetro dura mezzo millisecondo: se quel tempo varia di 0,05 ms la " +
            "velocità cambia del 10%. Derivare ingrandisce i disturbi, tanto più quanto sono rapidi: per questo in biomeccanica si " +
            "filtra la posizione prima di calcolare velocità e accelerazione [7, 8, 9].\n" +
            "Un filtro passa-basso lascia passare le variazioni lente e smorza quelle rapide. Il movimento volontario è lento, " +
            "vibrazioni e imprecisioni del sensore sono in gran parte rapide. Le due cose però si sovrappongono: ogni filtro è un " +
            "compromesso tra togliere disturbo e smussare il movimento vero [7, 11].\n" +
            "Il grafico mostra la differenza di fondo. Il 10 Hz liscia sempre su circa 54 ms. La media su 5 mm liscia su 100 ms a " +
            "0,05 m/s e su 2,5 ms a 2 m/s: molto da fermi, quasi niente al picco.",
            [Fig("filtri_risposta", "Che cosa lascia passare ogni filtro")],
            ["Toglie dalla velocità ciò che non può essere movimento dell'atleta."],
            ["Non distingue una vibrazione del filo da un movimento vero altrettanto rapido: smorza entrambi."],
            "Si filtra la posizione, poi si calcolano velocità e accelerazione."),

        new("Senza filtro (grezzo)",
            "La velocità è 1 mm ÷ il tempo tra due campioni. È il dato più vicino al sensore, ma non per forza al movimento: il massimo " +
            "di una curva disturbata cade quasi sempre su una cresta del disturbo, quindi tende a essere troppo alto.\n" +
            "Nelle nostre prove con carico la velocità massima grezza era in media il 3,8% sopra quella a 10 Hz. Nei dati c'erano una " +
            "vibrazione di circa 20 Hz, ampia 0,3 mm, e l'ondulazione ogni 6,9 mm del sensore: il grezzo le contiene entrambe, perché " +
            "calcolare la velocità scatto per scatto trasmette le imperfezioni dell'encoder [22]. Nella simulazione, " +
            "dove il valore giusto è noto, il grezzo sbagliava in media del 4-5% in più.",
            [Fig("filtri_picco", "Lo stesso picco con i tre metodi")],
            ["Nessuna informazione tolta: serve per controllare il sensore e la qualità di una registrazione.",
             "Non smussa i movimenti rapidissimi.",
             "Trova l'inversione con l'errore tipico più piccolo: 11 ms contro 25 del 10 Hz."],
            ["Velocità massima sistematicamente troppo alta.",
             "Istante del picco meno stabile: fino a 20 ms di errore nel 95% dei casi simulati, contro 4-7 del 10 Hz.",
             "Ogni tanto sbaglia l'inversione di quasi mezzo secondo.",
             "Accelerazione, forza e potenza inutilizzabili."],
            "Solo per confronto, nella finestra «Analisi della ripetizione» dello Storico."),

        new("Media mobile su 5 mm",
            "La velocità è 5 mm ÷ il tempo impiegato a percorrerli. La media mobile è un ottimo modo per ridurre il rumore casuale " +
            "mantenendo i cambi bruschi, ma separa male le frequenze [5]. Qui c'è un limite in più: la finestra è fissa nello " +
            "spazio, quindi nel tempo cambia con la velocità.\n" +
            "A 1,5 m/s dura solo 3 ms, mentre la vibrazione trovata negli squat ha un periodo di circa 50 ms: passa quasi intera. " +
            "Per questo al picco la media su 5 mm è vicina al grezzo: +3,1% rispetto al 10 Hz negli squat con carico, +1,8% nei " +
            "salti senza carico.",
            [],
            ["Semplice da spiegare e da rifare con un foglio di calcolo.",
             "Non richiede il ricampionamento.",
             "Conserva i cambi rapidi di velocità.",
             "Attenua i difetti dell'encoder più corti di 5 mm; quello di 6,9 mm lo riduce solo a un terzo."],
            ["Liscia in modo diverso a ogni velocità: due serie a carichi diversi sono trattate con due filtri diversi.",
             "Al picco non toglie la vibrazione; piano liscia troppo e sposta l'inizio della salita (fino a 31 ms nel 95% delle prove, contro 9).",
             "Rende instabile l'accelerazione, e con lei la fine della spinta."],
            "Scartata per le misure; disponibile per confronto nella finestra «Analisi della ripetizione» dello Storico."),

        new("Filtro a 10 Hz",
            "È un filtro di Butterworth [1], scelto perché non altera le variazioni lente: sotto i 5 Hz resta oltre il 99% del segnale. È " +
            "di uso comune in biomeccanica [7] e, per dati di posizione da derivare due volte, resta una buona scelta [6]. Il suo " +
            "difetto è che può oscillare un poco dopo cambi molto bruschi [6].\n" +
            "Il programma lo passa in avanti e poi all'indietro [4]: i ritardi si annullano e il picco resta al suo posto. Passato " +
            "una volta sola lo sposterebbe di circa 45 ms.\n" +
            "Per chi vuole confrontare con altri lavori: ogni passata è del 4° ordine con taglio a 10 Hz. Dopo le due passate a 10 Hz " +
            "resta il 50% dell'ampiezza, a 20 Hz lo 0,4%. Il taglio a −3 dB, quello di solito dichiarato, è quindi a circa 9 Hz.\n" +
            "La frequenza giusta non è uguale per tutti: dipende dal movimento e dal campionamento, e si sceglie guardando i propri " +
            "dati [7, 10]. Nelle nostre simulazioni tra 8 e 15 Hz cambia poco: 6 Hz comincia ad abbassare il picco, 20 Hz lascia " +
            "passare parte della vibrazione.",
            [Fig("filtri_errore", "Quanto si sbaglia sul picco"), Fig("filtri_ritardo", "Avanti e indietro: il filtro non ritarda il picco")],
            ["Si comporta allo stesso modo a tutte le velocità: i confronti tra carichi e tra giorni sono alla pari.",
             "Errore più piccolo dei tre nelle simulazioni: velocità massima +0,6-1,8%, istante del picco entro 4-7 ms.",
             "Non ritarda il segnale.",
             "Permette di calcolare un'accelerazione utilizzabile."],
            ["Smussa i movimenti molto rapidi: nei salti il picco può risultare un po' più basso del vero.",
             "Allarga l'inizio e la fine delle fasi: rispetto ai 5 mm durano 25-35 ms in più e le velocità medie sono circa il 3,5% più basse.",
             "Le nostre simulazioni partono da curve già lisce, e questo lo favorisce un po'.",
             "I valori non sono confrontabili direttamente con apparecchi che filtrano in altro modo."],
            "Usato per tutte le misure, i profili e i report."),

        new("Accelerazione, forza e potenza",
            "L'accelerazione si ricava derivando due volte la posizione, quindi il disturbo viene ingrandito due volte [7, 9]. Nel " +
            "grafico le due curve di velocità quasi coincidono, quelle di accelerazione no. Con i 5 mm la spinta sembrerebbe finire " +
            "130 ms prima, per colpa di un solo dente della curva, e la MPV cambierebbe con lei.\n" +
            "Con un encoder a filo è il punto più delicato. In uno studio su salti con 40 kg la forza di picco era ripetibile anche dal " +
            "filo, ma le misure forza-tempo ricavate dalla posizione variavano da un giorno all'altro dal 7,7 al 93,6%, contro 5,1-51,8% " +
            "con la pedana [26]. Nello squat con salto un solo sensore ha sovrastimato forza e potenza di picco [25].\n" +
            "Altri risultati sono più favorevoli: uno studio su salti, con il filo agganciato alla vita, ha trovato una buona corrispondenza per la forza [19]: " +
            "vale per quello strumento e quei salti, non è una verifica del nostro.",
            [Fig("filtri_accelerazione", "Perché forza e accelerazione hanno bisogno del 10 Hz")],
            ["Forza e potenza medie abbastanza stabili per seguire la stessa persona nello stesso esercizio."],
            ["Sono stime: la forza è calcolata, non misurata, e dipende dalla massa corporea inserita.",
             "Anche a 10 Hz i valori istantanei cambiano molto con il filtro."],
            "Sempre a 10 Hz, anche quando nell'analisi della ripetizione si accendono gli altri filtri. Per lo stesso motivo non si mostrano forza e potenza " +
            "massime, RFD e accelerazioni massime."),

        new("Un misto dei filtri",
            "L'idea: usare un filtro diverso secondo la velocità, per esempio il grezzo quando si va piano e il 10 Hz al picco. Ne abbiamo " +
            "provati sei in 96 simulazioni. Al picco un buon misto usa il 10 Hz, quindi dà lo stesso risultato. Piano, in fondo allo " +
            "squat, mancano i campioni, e nessun filtro può ricostruire quello che il sensore non ha visto.",
            [Fig("scelte_misto", "Mescolare i filtri non conviene")],
            ["Con il grezzo quando si va piano l'inversione è di solito più precisa: 11 ms invece di 25."],
            ["Nessun miglioramento sulla velocità massima.",
             "Con il grezzo o i 5 mm quando si va piano, errori rari ma molto grandi sull'inversione: fino a 320-470 ms.",
             "Nel passaggio da un filtro all'altro la velocità può fare scalini, che l'accelerazione ingrandisce.",
             "Due squat diversi sarebbero misurati con regole diverse."],
            "Scartato."),

        new("Inizio e fine della salita: 0,05 m/s",
            "La salita comincia quando la velocità supera 0,05 m/s e finisce quando torna sotto. Serve una soglia perché da quasi fermi " +
            "la velocità trema intorno allo zero. Da questa scelta dipendono durata, velocità media e MPV: apparecchi con soglie " +
            "diverse danno medie diverse anche con lo stesso movimento.\n" +
            "Le soste fino a 0,10 s non interrompono la salita. Un tratto conta se dura almeno 0,15 s e supera 100 mm; la ripetizione conta se " +
            "la salita supera lo spostamento minimo dell'esercizio, di norma anch'esso 100 mm: così piccoli aggiustamenti e rimbalzi non diventano ripetizioni.",
            [],
            ["Una sosta in fondo non abbassa la velocità media.",
             "Con il 10 Hz l'inizio è stabile: errore tipico 2 ms, entro 9 ms nel 95% delle prove."],
            ["È un valore convenzionale.",
             "Se si riparte pianissimo il punto in cui si supera la soglia può spostarsi molto.",
             "È la zona in cui l'encoder dà meno informazioni: uno scatto ogni 20 ms.",
             "I primi e gli ultimi millimetri, fatti sotto la soglia, non contano nella media."],
            "0,05 m/s per tutte le misure, tranne il tempo al picco di V."),

        new("Tempo al picco di V: dall'inversione",
            "L'inversione è l'ultimo istante, prima della salita, in cui il carico smette di scendere. È il vero inizio della risalita, quindi " +
            "il tempo al picco si conta da lì. Negli esercizi che partono da fermo, come lo stacco, si conta da 0,05 m/s.\n" +
            "Abbiamo provato a usarla per tutte le misure. Sui 32 squat con carico la MPV scendeva del 13% (mediana) e fino al 49%. Nella " +
            "ripetizione del grafico passava da 0,80 a 0,41 m/s solo per una sosta di 0,8 s: sarebbe sembrata fatica.",
            [Fig("scelte_inizio", "Da dove far partire la salita")],
            ["Corrisponde a quello che si vede: dal punto in cui si riparte al punto più veloce.",
             "Le altre misure restano protette dalle soste."],
            ["La sosta in fondo entra nel tempo: si confrontano solo ripetizioni con partenze simili.",
             "L'inversione ha un errore tipico di circa 25 ms, fino a 100 nei casi difficili: differenze sotto i 50 ms non contano.",
             "Il tempo al picco può risultare più lungo della durata della salita, che parte da 0,05 m/s."],
            "Dall'inversione, solo per questa misura."),

        new("V media: spostamento ÷ tempo",
            "La velocità media è lo spostamento della fase diviso la sua durata, in salita e in discesa. È la definizione della fisica e si " +
            "può rifare a mano. La media dei valori istantanei dà quasi lo stesso numero: su 149 ripetizioni la differenza massima " +
            "era 0,005 m/s.\n" +
            "In uno studio sulla panca con lancio la velocità media era la più adatta a stimare la percentuale del massimale, meglio di " +
            "MPV e velocità massima [17].",
            [Fig("scelte_medie", "Due medie diverse: V media e MPV")],
            ["Verificabile con spostamento e durata mostrati in tabella.",
             "Risente poco del filtro: dipende solo dai due estremi."],
            ["Con carichi leggeri comprende anche la frenata finale, che non è spinta.",
             "Dove si spinge fino in fondo può differire di un centesimo dalla MPV, che è una media di valori istantanei.",
             "In discesa conta solo il tratto sopra 0,05 m/s, un po' più corto dello spostamento eccentrico totale."],
            "Spostamento ÷ durata, per salita e discesa."),

        new("MPV e fase propulsiva",
            "La MPV è la velocità media della sola parte in cui si spinge: finisce quando il carico decelera più della gravità (a < −9,81 " +
            "m/s²), cioè quando l'atleta sta frenando. Con carichi leggeri la frenata è lunga e includerla fa sottovalutare l'atleta; " +
            "nella panca scompare intorno al 76% del massimale [13]. Il legame tra MPV e percentuale del massimale è molto stretto, " +
            "sempre nella panca [14].\n" +
            "La perdita di velocità nella serie è legata ai segni di fatica, meccanici e metabolici [15], e la soglia a cui ci si ferma " +
            "influenza gli adattamenti: nello squat, fermarsi al 20% ha dato una forza simile e un salto migliore rispetto al 40% [16].",
            [],
            ["Rende confrontabili carichi leggeri e pesanti.",
             "È una delle misure più usate negli studi sull'allenamento basato sulla velocità."],
            ["Dipende dall'accelerazione, quindi dal filtro.",
             "Le relazioni pubblicate valgono per gli esercizi e gli strumenti di quegli studi: meglio il profilo personale."],
            "Media dei valori istantanei fino alla fine della spinta, a 10 Hz."),

        new("Nei salti la salita finisce allo stacco",
            "In volo i piedi non spingono più e il bilanciere sale solo per inerzia: contare il volo falserebbe durata e medie. Il " +
            "programma mette lo stacco dove, dopo il picco, l'accelerazione scende sotto −9,81 m/s². Lo considera un salto solo se si " +
            "sale almeno 120 mm oltre la posizione iniziale e la velocità allo stacco è di almeno 1 m/s.\n" +
            "Lo strumento adatto per vedere lo stacco è la pedana di forza [20]: qui è una stima dal movimento del filo, che segue il " +
            "bilanciere e non i piedi.",
            [],
            ["Durata, V media e spostamento descrivono la spinta e non il volo."],
            ["Lo stacco è stimato, non misurato.",
             "Un salto molto basso può essere letto come squat."],
            "Fine della salita allo stacco. Salti e squat restano nello stesso profilo: a carico leggero, alla massima velocità, si salta."),

        new("Profondità dalla posizione iniziale",
            "Lo spostamento eccentrico si misura dalla posizione in piedi prima della prima discesa, non da dove finisce la ripetizione " +
            "precedente. La forza che si riesce a esprimere cambia con l'angolo delle articolazioni: due squat a profondità diverse non " +
            "sono confrontabili anche se la velocità è uguale. Nei profili e nei confronti il programma avvisa quando le profondità " +
            "si scostano oltre la tolleranza scelta.\n" +
            "Durante l'allenamento ogni ripetizione si confronta con l'obiettivo scritto o, se manca, con la prima ripetizione valida della seduta.",
            [],
            ["Tutte le ripetizioni hanno lo stesso riferimento.",
             "Si riconoscono i confronti falsati dalla profondità."],
            ["Se l'atleta non è ben dritto prima della prima discesa, tutta la serie risulta meno profonda.",
             "Se durante la serie ci si sposta o non ci si raddrizza del tutto, lo scostamento può sbagliare di qualche centimetro.",
             "Dipende da dove si aggancia il filo: verso l'estremità del bilanciere lo spostamento può risultare più lungo [27]."],
            "Posizione iniziale come zero della serie."),

        new("Quanto fidarsi",
            "Non abbiamo ancora confrontato il programma con uno strumento di riferimento. Gli errori indicati qui vengono da simulazioni. Una " +
            "pedana di forza direbbe quanto sono giuste forza, potenza e stacco, ma segue il baricentro e non il bilanciere; per la " +
            "velocità del bilanciere serve un sistema video di precisione.\n" +
            "In un confronto tra cinque tecnologie i sensori a filo che misurano direttamente la velocità erano i più affidabili; quelli che " +
            "misurano la posizione, come il nostro, venivano subito dopo insieme ai sistemi ottici. Con questi ultimi due la più " +
            "piccola differenza rilevabile era 0,06-0,11 m/s [18]. Una revisione di 44 studi avverte però che molti non usavano uno " +
            "strumento di riferimento adeguato [30].",
            [],
            ["Il metodo è sempre lo stesso: per seguire un atleta nel tempo conta più del valore assoluto."],
            ["I valori assoluti non sono certificati.",
             "Una differenza piccola tra due giorni può essere solo variabilità: conviene misurare quanto cambiano i numeri a parità di tutto."],
            "Fidarsi prima di spostamenti, durate e velocità medie, poi della velocità massima; usare forza, potenza e tempo al picco " +
            "solo per confronti alla pari."),
    ];

    /// <summary>Riferimenti controllati su Crossref, PubMed o sul sito dell'editore il 25/12/2026.</summary>
    public static IReadOnlyList<FonteGuida> Fonti { get; } = new[]
    {
        "Butterworth S. On the theory of filter amplifiers. Experimental Wireless & the Wireless Engineer, 1930; 7: 536-541.",
        "Shannon C.E. Communication in the presence of noise. Proceedings of the IRE, 1949; 37(1): 10-21. doi:10.1109/JRPROC.1949.232969",
        "Marvasti F. (a cura di). Nonuniform Sampling: Theory and Practice. Springer, 2001. doi:10.1007/978-1-4615-1229-5",
        "Gustafsson F. Determining the initial states in forward-backward filtering. IEEE Transactions on Signal Processing, 1996; 44(4): 988-992. doi:10.1109/78.492552",
        "Smith S.W. The Scientist and Engineer's Guide to Digital Signal Processing, cap. 15: Moving Average Filters. California Technical Publishing, 1997. www.dspguide.com",
        "Robertson D.G.E., Dowling J.J. Design and responses of Butterworth and critically damped digital filters. Journal of Electromyography and Kinesiology, 2003; 13(6): 569-573. doi:10.1016/S1050-6411(03)00080-4",
        "Winter D.A. Biomechanics and Motor Control of Human Movement, 4ª ed. Wiley, 2009. doi:10.1002/9780470549148",
        "Winter D.A., Sidwall H.G., Hobson D.A. Measurement and reduction of noise in kinematics of locomotion. Journal of Biomechanics, 1974; 7(2): 157-159. doi:10.1016/0021-9290(74)90056-6",
        "Pezzack J.C., Norman R.W., Winter D.A. An assessment of derivative determining techniques used for motion analysis. Journal of Biomechanics, 1977; 10(5-6): 377-382. doi:10.1016/0021-9290(77)90010-0",
        "Yu B., Gabriel D., Noble L., An K.-N. Estimate of the optimum cutoff frequency for the Butterworth low-pass digital filter. Journal of Applied Biomechanics, 1999; 15(3): 318-329. doi:10.1123/jab.15.3.318",
        "Crenna F., Rossi G.B., Berardengo M. Filtering biomechanical signals in movement analysis. Sensors, 2021; 21(13): 4580. doi:10.3390/s21134580",
        "Bardella P. e altri. Optimal sampling frequency in recording of resistance training exercises. Sports Biomechanics, 2017; 16(1): 102-114. doi:10.1080/14763141.2016.1205652",
        "Sánchez-Medina L., Pérez C.E., González-Badillo J.J. Importance of the propulsive phase in strength assessment. International Journal of Sports Medicine, 2010; 31(2): 123-129. doi:10.1055/s-0029-1242815",
        "González-Badillo J.J., Sánchez-Medina L. Movement velocity as a measure of loading intensity in resistance training. International Journal of Sports Medicine, 2010; 31(5): 347-352. doi:10.1055/s-0030-1248333",
        "Sánchez-Medina L., González-Badillo J.J. Velocity loss as an indicator of neuromuscular fatigue during resistance training. Medicine & Science in Sports & Exercise, 2011; 43(9): 1725-1734. doi:10.1249/MSS.0b013e318213f880",
        "Pareja-Blanco F. e altri. Effects of velocity loss during resistance training on athletic performance, strength gains and muscle adaptations. Scandinavian Journal of Medicine & Science in Sports, 2017; 27(7): 724-735. doi:10.1111/sms.12678",
        "García-Ramos A. e altri. Mean velocity vs. mean propulsive velocity vs. peak velocity: which variable determines bench press relative load with higher reliability? Journal of Strength and Conditioning Research, 2018; 32(5): 1273-1279. doi:10.1519/JSC.0000000000001998",
        "Courel-Ibáñez J. e altri. Reproducibility and repeatability of five different technologies for bar velocity measurement in resistance training. Annals of Biomedical Engineering, 2019; 47(7): 1523-1538. doi:10.1007/s10439-019-02265-6",
        "Cronin J.B., Hing R.D., McNair P.J. Reliability and validity of a linear position transducer for measuring jump performance. Journal of Strength and Conditioning Research, 2004; 18(3): 590-593. PubMed 15320688",
        "Linthorne N.P. Analysis of standing vertical jumps using a force platform. American Journal of Physics, 2001; 69(11): 1198-1204. doi:10.1119/1.1397460",
        "Brown R.H., Schneider S.C., Mulligan M.G. Analysis of algorithms for velocity estimation from discrete position versus time data. IEEE Transactions on Industrial Electronics, 1992; 39(1): 11-19. doi:10.1109/41.121906",
        "Merry R.J.E., van de Molengraft M.J.G., Steinbuch M. Velocity and acceleration estimation for optical incremental encoders. IFAC Proceedings Volumes, 2008; 41(2): 7570-7575. doi:10.3182/20080706-5-KR-1001.01280",
        "Micro-Epsilon Messtechnik. Error influences of draw-wire sensors. Nota tecnica T013 del costruttore (non è uno studio scientifico). www.micro-epsilon.com",
        "Cormie P., McBride J.M., McCaulley G.O. Validation of power measurement techniques in dynamic lower body resistance exercises. Journal of Applied Biomechanics, 2007; 23(2): 103-118. doi:10.1123/jab.23.2.103",
        "Cormie P., Deane R., McBride J.M. Methodological concerns for determining power output in the jump squat. Journal of Strength and Conditioning Research, 2007; 21(2): 424-430. doi:10.1519/R-19605.1",
        "Hansen K.T., Cronin J.B., Newton M.J. The reliability of linear position transducer and force plate measurement of explosive force-time variables during a loaded jump squat in elite athletes. Journal of Strength and Conditioning Research, 2011; 25(5): 1447-1456. doi:10.1519/JSC.0b013e3181d85972",
        "Appleby B.B., Banyard H., Cormack S.J., Newton R.U. Validity and reliability of methods to determine barbell displacement in heavy back squats: implications for velocity-based training. Journal of Strength and Conditioning Research, 2020; 34(11): 3118-3123. doi:10.1519/JSC.0000000000002803",
        "Fritschi R., Seiler J., Gross M. Validity and effects of placement of velocity-based training devices. Sports, 2021; 9(9): 123. doi:10.3390/sports9090123",
        "Lecocq T., Truchon M., Tordi N., Gouelle A. From straight lines to curved paths: validity and reliability of linear position transducers to assess linear and angular motion. Sensors, 2025; 25(19): 5987. doi:10.3390/s25195987",
        "Weakley J. e altri. The validity and reliability of commercially available resistance training monitoring devices: a systematic review. Sports Medicine, 2021; 51(3): 443-502. doi:10.1007/s40279-020-01382-w",
    }.Select((testo, i) => new FonteGuida(i + 1, testo)).ToList();

    /// <summary>
    /// Capitoli che contengono il testo, senza maiuscole né accenti; tutti se si cerca il titolo della parte o la bibliografia.
    /// </summary>
    public static IReadOnlyList<CapitoloGuida> Cerca(string testo)
    {
        string t = testo.Trim();
        var confronto = CultureInfo.GetCultureInfo("it-IT").CompareInfo;
        bool Contiene(string s) => confronto.IndexOf(s, t, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
        if (t.Length == 0 || Contiene(Titolo) || Contiene("Bibliografia")) return Tutti;
        return Tutti.Where(c => Contiene(c.Titolo) || Contiene(c.Testo) || Contiene(c.Scelta) || c.Pro.Concat(c.Contro).Any(Contiene)
            || c.Figure.Any(f => Contiene(f.Titolo))).ToList();
    }

    /// <summary>Le fonti citate nei capitoli dati, in ordine.</summary>
    public static IReadOnlyList<FonteGuida> FontiCitate(IEnumerable<CapitoloGuida> capitoli)
    {
        var numeri = capitoli.SelectMany(c => System.Text.RegularExpressions.Regex.Matches(string.Join(' ', c.Pro.Concat(c.Contro).Prepend(c.Testo)), @"\[([\d, ]+)\]"))
            .SelectMany(m => m.Groups[1].Value.Split(',')).Select(n => int.Parse(n, CultureInfo.InvariantCulture)).ToHashSet();
        return Fonti.Where(f => numeri.Contains(f.Numero)).ToList();
    }
}
