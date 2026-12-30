namespace ErgoSpeed.Analysis.Metriche;

/// <summary>Spiegazioni estese della Guida, per Id: che cosa vuol dire la misura, da dove viene e che cosa non dice.</summary>
internal static class TestiGuida
{
    public static string Dettagli(string id) => Testi[id];

    private static readonly Dictionary<string, string> Testi = new()
    {
        // Come si misura
        ["base_segnale"] =
            "Il sensore misura una sola cosa: di quanto è uscito il filo, un campione ogni millimetro, con l'istante preciso. " +
            "Tutto il resto si ricava da lì. La velocità dice quanto in fretta cambia la posizione, l'accelerazione quanto in " +
            "fretta cambia la velocità. A ogni passaggio i piccoli disturbi si ingrandiscono: per questo le misure di spazio e " +
            "durata sono le più precise, poi vengono le velocità, e infine forza e potenza.",
        ["base_fasi"] =
            "La salita (concentrica) è il tratto in cui si solleva il carico, la discesa (eccentrica) quello in cui lo si riporta " +
            "giù. L'inizio e la fine sono i punti in cui la velocità supera e poi scende sotto 0,05 m/s: i pochi millimetri " +
            "fatti più lentamente, all'inizio e alla fine, non contano. I movimenti troppo piccoli o troppo brevi vengono " +
            "scartati, così togliere il bilanciere dal supporto non diventa una ripetizione. Negli esercizi che iniziano con la " +
            "discesa, come lo squat, non conta nemmeno la salita fatta prima della prima discesa. Nelle " +
            "trazioni non conta la salita per raggiungere la sbarra, se poi si resta appesi almeno un secondo. Nei salti la salita " +
            "finisce allo stacco, perché in volo non si spinge più: è l'istante in cui la forza a terra arriva a zero (l'accelerazione " +
            "scende sotto −9,81 m/s²). Si riconosce un salto quando si sale almeno 120 mm oltre la posizione iniziale e allo stacco si va " +
            "ad almeno 1 m/s. Lo stacco è stimato dal filo, non misurato sotto i piedi. Dopo un salto ci si piega per ammortizzare e ci si " +
            "rialza: anche se si scende molto, come con i carichi pesanti, non è una ripetizione e non conta, a meno che la risalita non sia un altro salto.",
        ["base_riferimento"] =
            "Serve a vedere subito se le ripetizioni sono tutte alla stessa profondità. Se l'obiettivo è scritto prima della serie vale " +
            "quello; se è vuoto, il riferimento lo fissa da sola la prima ripetizione valida, senza ripetizioni di prova: utile con i " +
            "carichi molto pesanti. Se quella ripetizione viene esclusa, il riferimento passa alla successiva. Vale per tutta la seduta, cioè per le serie dello stesso " +
            "esercizio, finché l'atleta non resta più di 30 minuti senza fare serie, di qualunque esercizio; dopo, si riparte dalla prima ripetizione. La tolleranza è di 25 mm in più o in meno e si " +
            "cambia nelle Impostazioni. Il riquadro della posizione diventa verde quando si arriva alla profondità giusta e giallo se si " +
            "scende troppo; il rosso compare solo quando si comincia a risalire senza esserci arrivati. Una ripetizione fuori tolleranza " +
            "conta lo stesso, ma lo scostamento è scritto nella tabella e nel messaggio di fine serie. Esempio: riferimento 245 mm, ripetizione di 329 mm = +84, giallo; " +
            "una di 150 mm = −95, rosso.",
        ["base_massa"] =
            "Nello squat non si solleva solo il bilanciere ma anche il proprio corpo, nella panca solo il bilanciere. La quota di " +
            "massa corporea è scritta in ogni esercizio: 1 = tutto il corpo, 0 = niente. Esempio: squat con 40 kg e atleta di " +
            "60 kg, quota 1: massa del sistema 100 kg, peso 981 N. Se la massa corporea della sessione è sbagliata, sono " +
            "sbagliate anche forza e potenza; velocità, spazi e tempi restano giusti.",
        ["base_propulsiva"] =
            "Nella salita il carico prima accelera, poi rallenta fino a fermarsi. Finché rallenta meno di quanto farebbe da solo per " +
            "la gravità (9,81 m/s in meno ogni secondo), l'atleta sta ancora spingendo. Quando rallenta più di così lo si sta " +
            "trattenendo, e la spinta è finita. Con carichi leggeri e veloci la frenata finale c'è quasi sempre; con " +
            "carichi medi e pesanti, o salendo piano anche senza carico, spesso non c'è affatto, perché a fermare il movimento basta " +
            "la gravità: allora la fase propulsiva è tutta la salita, e non è un errore. Esempio: picco a 1,11 m/s dopo 0,35 s e " +
            "fine a 1,09 s = si rallenta di circa 1,4 m/s ogni secondo, molto meno di 9,81. Attenzione: «spinta» non vuol dire «accelerazione»; il carico smette di " +
            "accelerare al picco di velocità, misurato da Tempo e Spazio al picco di V.",

        ["base_video"] =
            "Il video e il sensore partono in momenti diversi: per metterli insieme basta un istante che si riconosce in entrambi. Il più " +
            "facile è il punto più basso di una ripetizione: si ferma il video lì e si preme «Sincronizza qui». Nei salti si possono scegliere anche " +
            "l'atterraggio (la massima velocità in discesa, fino a 5 centesimi di secondo dopo che i piedi toccano terra), la fine dell'ammortizzazione, " +
            "cioè il punto più basso dopo il volo, e la fine della ripetizione, quando si è di nuovo in piedi. Da quel momento una linea sui " +
            "grafici segue il video, e un clic sul grafico porta il video a quell'istante. La sincronizzazione resta salvata. I video già salvati al rallentatore durano più del " +
            "gesto vero: per questi serve un secondo punto, meglio nell'ultima ripetizione, da cui si ricava di quanto sono rallentati. La " +
            "precisione dipende dal video: un fotogramma dura 33 millesimi a 30 al secondo e 8 a 120, quindi per i salti e i movimenti veloci " +
            "conviene filmare a 120 o più. Velocità e posizione vengono sempre dal sensore, mai dal video.",

        // Velocità
        ["v_media"] =
            "È lo spazio fatto in salita diviso per il tempo impiegato: dall'inizio della salita, in fondo, alla fine, in alto. " +
            "Nei salti finisce allo stacco. Comprende anche l'eventuale frenata finale, e con i carichi leggeri risulta quindi di " +
            "solito più bassa dell'MPV. Quando la percentuale propulsiva è 100, come nelle salite lente e nei salti, è " +
            "praticamente il numero dell'MPV: non è un errore, la spinta dura tutta la salita. L'MPV si calcola come media delle " +
            "velocità istante per istante, quindi tra i due può restare un centesimo di differenza per l'arrotondamento. Se in fondo c'è una fase isometrica, il tempo " +
            "parte da quando il carico si rimette in moto.",
        ["v_media_ecc"] =
            "È lo spazio fatto in discesa diviso per il tempo impiegato, dall'inizio alla fine della discesa: descrive il ritmo con cui si scende. La velocità è scritta come numero positivo, anche se il movimento va verso il " +
            "basso. La discesa finisce quando si va " +
            "sotto 0,05 m/s: gli ultimi millimetri, fatti quasi da fermi, contano nello spostamento eccentrico totale ma non qui.",
        ["v_picco"] =
            "È un solo istante della salita, il momento in cui il carico smette di accelerare e comincia a rallentare. Ha senso " +
            "soprattutto nei gesti esplosivi (salti, squat veloci), dove la media nasconde il momento migliore. " +
            "Dipende da un istante solo, quindi cambia da una ripetizione all'altra più della media.",
        ["v_picco_ecc"] =
            "È l'istante in cui la discesa è più veloce: prima il carico prende velocità, dopo lo si frena. Va letta insieme a " +
            "V media eccentrica: se le due sono vicine la discesa è stata a ritmo costante.",
        ["tempo_picco_v"] =
            "Dice quanto si impiega, dal punto in cui si smette di scendere, per arrivare alla velocità massima. Parte " +
            "dall'inversione, mentre durata, medie, MPV e accelerazione media partono quando la salita supera 0,05 m/s: per questo può " +
            "essere anche più lungo della durata. Se in fondo si resta quasi fermi o si risale pianissimo, quel tempo può essere compreso: confrontare " +
            "ripetizioni con la stessa partenza. Da non confondere con la fase " +
            "propulsiva, che continua anche dopo il picco finché si spinge.",
        ["spazio_picco_v"] =
            "È la strada fatta dall'inizio della salita fino al punto in cui la velocità è massima; lo spostamento concentrico è " +
            "invece quella di tutta la salita. Esempio: 420 mm con spostamento 700 mm vuol dire picco al 60% del movimento. Se, a " +
            "parità di carico, si sposta molto tra una ripetizione e l'altra, è cambiato il modo di spingere.",
        ["acc_media"] =
            "Dice quanto in fretta si prende velocità: nel grafico della velocità è la pendenza della retta che va dall'inizio " +
            "della salita al picco. Esempio: picco di 2,00 m/s dopo 0,40 s = 5,0 m/s². Viene da una velocità e da un tempo, non " +
            "dalla derivata seconda della posizione, quindi risente poco del filtro. Ha senso nei gesti esplosivi, salti e squat " +
            "veloci, dove sui tracciati veri cambia poco tra ripetizioni simili (da 5 a 8 m/s²). Nelle salite lente il picco di " +
            "velocità è piatto e cade ora presto ora tardi: con velocità simili si sono visti valori da 0,7 a 5 m/s². Lì conviene " +
            "guardare la V media.",
        ["spazio_picco_v_ecc"] =
            "È la strada fatta scendendo prima di cominciare a frenare. Più il valore è vicino allo spazio totale della discesa, " +
            "più la frenata è concentrata negli ultimi centimetri.",

        // Spinta
        ["mpv"] =
            "Toglie dalla media l'eventuale frenata finale, che con i carichi leggeri abbassa la V media anche se l'atleta ha spinto " +
            "al massimo. Così carichi leggeri e pesanti si confrontano alla pari: per questo è la metrica principale predefinita, " +
            "usata per perdita, profili e stime. Nei salti è la media fino allo stacco, poco dopo il picco di velocità: " +
            "tra i due si spinge ancora, ma meno del peso, e quindi si rallenta già. Quando la percentuale propulsiva è 100 è la media di tutta la salita, cioè " +
            "praticamente la V media (al più un centesimo di differenza).",
        ["percentuale_propulsiva"] =
            "Dice se c'è stata una frenata finale e quanto è durata. 100 = il carico si è fermato senza che l'atleta lo trattenesse: " +
            "è normale con carichi medi e pesanti e nelle salite lente, di solito quando la velocità media è sotto circa 0,8 m/s. Con carichi leggeri " +
            "scende anche al 70%. Nei salti è sempre 100, perché la salita finisce allo stacco. Durata propulsiva in secondi = durata × percentuale ÷ 100.",
        ["potenza_media_spinta"] =
            "È la potenza tenuta in media durante la spinta. A parità di carico segue da vicino la velocità; serve soprattutto a " +
            "confrontare carichi diversi, per vedere a quale si produce più potenza. " +
            "La forza media di spinta non ha una colonna: quando la spinta è tutta la salita è sempre uguale al peso del " +
            "sistema. Resta usata nel profilo forza-velocità.",

        // Ripetizione
        ["ampiezza"] =
            "È la strada fatta dal filo in tutta la salita, dall'inizio alla fine. Dipende dalla statura e dalla profondità. Se cala durante " +
            "la serie, le ultime ripetizioni sono più corte e la loro velocità non è confrontabile con le prime. Nei salti si ferma allo " +
            "stacco: l'altezza raggiunta in volo si legge in Spostamento concentrico oltre la posizione iniziale. La strada " +
            "fatta fino al momento più veloce è invece lo Spazio al picco di V.",
        ["da_iniziale_ecc"] =
            "Si misura fino al punto più basso raggiunto prima di risalire. La posizione iniziale è quella da cui comincia la prima discesa della serie, la stessa per tutte le ripetizioni. " +
            "Per questo la misura non cambia se si scende dopo un salto o dalle punte: uno squat e un salto con la stessa " +
            "profondità danno lo stesso valore. Se cala durante la serie, l'atleta sta riducendo la profondità. Tra atleti di " +
            "statura diversa, gli stessi millimetri corrispondono ad angoli diversi. Manca negli esercizi che iniziano in " +
            "concentrica, come stacco e trazioni, dove vale lo spostamento eccentrico totale. Se l'atleta si sposta durante la serie, il " +
            "riferimento può cambiare di qualche centimetro. È la misura che decide se due prove dello stesso atleta si possono " +
            "confrontare a parità di carico, perché la forza dipende dall'angolo al ginocchio. Nei Profili e nel confronto nel tempo " +
            "un carico o una sessione viene segnalato quando la sua profondità media si scosta dalla mediana degli altri di più " +
            "della tolleranza scelta nelle Impostazioni (25 mm se non la cambi). In Allenamento ogni ripetizione si confronta con la profondità di riferimento (vedi la voce omonima in «Come si misura»): " +
            "fuori tolleranza conta lo stesso, ma viene segnalata. Un profilo si può creare anche solo con le " +
            "ripetizioni scese tra due profondità: il programma propone l'obiettivo di profondità dell'atleta, o la mediana della " +
            "sessione, più e meno la tolleranza.",
        ["ampiezza_ecc"] =
            "È la strada fatta dal filo in tutta la discesa, dall'inizio alla fine, anche quando comincia sopra la posizione " +
            "iniziale. Nei salti consecutivi comprende quindi il volo. Si misura fino al punto più basso. Una sosta fino " +
            "a mezzo secondo a metà discesa non la interrompe. Manca nelle ripetizioni senza discesa.",
        ["parziale_ecc"] =
            "Nello squat la discesa viene prima della spinta: il valore dice quindi quanto si era saliti nella ripetizione " +
            "precedente. Nella prima ripetizione è sempre 0. Esempio: totale 850 mm e dalla posizione iniziale 600 mm = 250 mm. " +
            "Differenze di 2 o 3 centimetri sono normali anche senza saltare.",
        ["oltre_iniziale"] =
            "Nei salti arriva al punto più alto del volo, anche se la salita finisce allo stacco. Riguarda la stessa ripetizione, quindi mostra subito un salto, anche singolo o all'ultima ripetizione. Non è l'altezza " +
            "del salto in senso stretto, perché comprende la spinta sulle punte prima dello stacco; da sola non distingue le punte " +
            "da un salto basso. Manca negli esercizi che iniziano in concentrica.",
        ["durata"] =
            "Comprende tutta la salita: accelerazione, rallentamento ed eventuale frenata finale. Dipende sia dalla velocità sia " +
            "dallo spostamento: a parità di velocità, un atleta più alto ci mette di più. Nei salti il volo non è compreso.",
        ["durata_ecc"] =
            "È il tempo impiegato a scendere, dall'alto fino al fondo. La fase isometrica in fondo è esclusa; una breve sosta a metà discesa è compresa. È il valore da controllare " +
            "quando si prescrive un ritmo, per esempio 3 secondi di discesa.",
        ["rapporto_ecc_conc"] =
            "Riassume il ritmo della ripetizione in un numero. Esempio: discesa di 2,0 s e salita di 0,8 s = 2,5. Durante la " +
            "serie cala se, con la fatica, la salita rallenta e la discesa resta uguale.",
        ["pausa"] =
            "È il passaggio tra la frenata della discesa e la spinta della salita, spesso chiamato anche fase di ammortizzazione: il " +
            "bilanciere è quasi fermo, sotto 0,05 m/s, mentre i muscoli smettono di frenare e cominciano a spingere. Il nome dice " +
            "che il bilanciere non si sposta, non che i muscoli abbiano lunghezza costante. Ha due significati diversi secondo come " +
            "si esegue. Con una sosta vera in fondo misura la sosta. Nel movimento continuo il bilanciere passa per lo zero in un " +
            "istante, e allora misura quanto è rapida l'inversione: più forte si frena e si riparte, più è breve. Sui tracciati " +
            "veri: rimbalzi e salti 0,02–0,05 s, squat continui 0,06–0,13 s, squat con sosta 0,17–0,19 s. Una fase breve sfrutta " +
            "il rimbalzo elastico dei muscoli; una lunga lo toglie e rende la salita più faticosa. Cambiando il filtro varia di " +
            "pochi millesimi, ma dipende molto dalla soglia: la stessa inversione vale 0,03 s con 0,03 m/s e 0,07 s con 0,08 m/s. " +
            "Per questo il numero va confrontato con lo stesso atleta e lo stesso esercizio, non con valori di libri o di pedane " +
            "di forza. Non compare negli esercizi che cominciano con la salita, come lo stacco.",
        ["tempo_sotto_tensione"] =
            "È la somma delle parti della ripetizione e non comprende il tempo fermo in alto tra una ripetizione e l'altra. " +
            "Serve quando si programma il lavoro a tempo. Senza discesa è uguale alla durata della salita.",
        ["perdita"] =
            "Il riferimento è la velocità prevista dal profilo per quel carico, se c'è un profilo affidabile; altrimenti la ripetizione " +
            "più veloce fatta fino a quel momento nella serie. Esempio: riferimento 0,80 m/s e ripetizione a 0,68 m/s = 15%. " +
            "Le ripetizioni escluse non contano.",

        // Stime
        ["percentuale_1rm"] =
            "Traduce la velocità in intensità senza provare il massimale: ogni velocità corrisponde a una percentuale dell'1RM. Vale " +
            "se la ripetizione è fatta alla massima velocità possibile; andando piano di proposito la percentuale risulta " +
            "troppo alta. Non si mostra fuori da 0–150%, dove la retta non vale più.",
        ["ripetizioni_rimaste"] =
            "È la riserva di ripetizioni. Esempio: velocità 0,50 m/s, MVT 0,30 m/s e calo medio di 0,05 m/s per ripetizione = 4 " +
            "ripetizioni rimaste. Se la velocità non cala, la stima non si può fare e il valore manca.",

        // Profili
        ["uno_rm"] =
            "La velocità cala quasi in linea retta all'aumentare del carico: misurando almeno 3 carichi si traccia la retta e la si " +
            "prolunga fino alla velocità minima (MVT). Per ogni carico conta la ripetizione più veloce. Più il carico massimo " +
            "provato è vicino all'1RM, più la stima è precisa.",
        ["mvt"] =
            "È la velocità dell'ultima ripetizione che si riesce a completare, e cambia con l'esercizio: i valori di partenza del " +
            "programma sono 0,30 m/s per lo squat e 0,17 per la panca. Una MVT troppo bassa fa stimare un 1RM troppo alto.",
        ["r2"] =
            "1 vuol dire punti perfettamente allineati. Valori bassi indicano ripetizioni non fatte alla massima velocità, " +
            "spostamenti diversi o fatica tra un carico e l'altro. Non garantisce che il valore stimato sia giusto: dice solo che i " +
            "punti sono coerenti tra loro.",
        ["f0"] =
            "Per ogni carico si prende la ripetizione con l'MPV più alta e si segna la sua forza media di spinta (media di F sulla " +
            "fase propulsiva): più il movimento è veloce, meno forza si riesce a esprimere. F0 è dove la retta incontra velocità " +
            "zero. È un valore teorico, prolungato oltre i carichi provati, e comprende il peso del corpo se l'esercizio lo prevede.",
        ["v0"] =
            "È l'altro estremo della retta forza-velocità: la velocità a cui non resterebbe più forza da applicare. Non si può " +
            "raggiungere davvero, perché c'è sempre almeno il peso del corpo o del bilanciere. È una stima incerta, " +
            "soprattutto se mancano carichi leggeri.",
        ["pmax"] =
            "È la cima della curva della potenza, che si trova a metà tra forza e velocità: metà di F0 e metà di V0. Si può " +
            "migliorare aumentando F0, V0 o entrambe. Nell'Excel dei profili c'è anche divisa per la massa corporea.",
        ["sfv"] =
            "Descrive l'equilibrio tra forza e velocità, non il livello: due atleti con la stessa Pmax possono avere pendenze molto " +
            "diverse. È sempre negativa. Esempio: F0 = 2.400 N e V0 = 3 m/s danno −800 N·s/m.",
        ["carico_ottimale"] =
            "È il carico aggiunto, senza il peso del corpo. Si trova sulla retta carico-velocità alla metà di V0. Se risulta negativo " +
            "vuol dire che la potenza massima si avrebbe con meno del solo peso del corpo.",
        ["zone"] =
            "È la retta carico-velocità letta a passi del 5%. Esempio: se al 70% dell'1RM corrispondono 0,70 m/s, in " +
            "riscaldamento si aumenta il carico finché la velocità scende a quel valore. Vale per quell'atleta e " +
            "quell'esercizio.",
    };
}
