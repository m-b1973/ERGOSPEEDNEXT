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
            "durata sono le più precise, poi vengono le velocità, e infine accelerazione, forza, potenza e RFD.",
        ["base_fasi"] =
            "La salita (concentrica) è il tratto in cui si solleva il carico, la discesa (eccentrica) quello in cui lo si riporta " +
            "giù. L'inizio e la fine sono i punti in cui la velocità supera e poi scende sotto 0,05 m/s: i pochi millimetri " +
            "fatti più lentamente, all'inizio e alla fine, non contano. I movimenti troppo piccoli o troppo brevi vengono " +
            "scartati, così togliere il bilanciere dal supporto non diventa una ripetizione. Negli esercizi che iniziano con la " +
            "discesa, come lo squat, non conta nemmeno la salita fatta prima della prima discesa. Nelle " +
            "trazioni non conta la salita per raggiungere la sbarra, se poi si resta appesi almeno un secondo. Nei salti la salita " +
            "finisce allo stacco, perché in volo non si spinge più: è l'istante in cui la forza a terra arriva a zero (l'accelerazione " +
            "scende sotto −9,81 m/s²). Si riconosce un salto quando si sale almeno 100 mm oltre la posizione iniziale e allo stacco si va " +
            "ad almeno 1 m/s. Lo stacco è stimato dal filo, non misurato sotto i piedi.",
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

        // Velocità
        ["v_media"] =
            "Comprende tutta la salita, anche l'eventuale frenata finale, e con i carichi leggeri risulta quindi di solito più bassa " +
            "dell'MPV. Nei salti finisce allo stacco, quindi è uguale all'MPV. " +
            "Quando la percentuale propulsiva è 100 le due velocità sono lo stesso numero: per questo il programma ne mostra " +
            "una sola, quella scelta come metrica principale nelle Impostazioni. V media concentrica compare nelle serie registrate con " +
            "«Velocità media» e in quelle importate dal vecchio programma. Si ritrova anche come spostamento concentrico ÷ durata concentrica.",
        ["v_media_ecc"] =
            "Descrive il ritmo con cui si scende. La velocità è scritta come numero positivo, anche se il movimento va verso il " +
            "basso. Moltiplicata per la durata della discesa dà quasi esattamente lo spostamento eccentrico totale.",
        ["v_picco"] =
            "È un solo istante della salita, il momento in cui il carico smette di accelerare e comincia a rallentare. Ha senso " +
            "soprattutto nei gesti esplosivi (salti, squat veloci), dove la media nasconde il momento migliore. " +
            "Dipende da un istante solo, quindi cambia da una ripetizione all'altra più della media.",
        ["v_picco_ecc"] =
            "È l'istante in cui la discesa è più veloce: prima il carico prende velocità, dopo lo si frena. Va letta insieme a " +
            "V media eccentrica: se le due sono vicine la discesa è stata a ritmo costante.",
        ["tempo_picco_v"] =
            "Dice quanto dura la parte di salita che porta alla velocità massima, quella in cui la forza supera il peso. " +
            "Confrontata con la durata dice quanta parte della salita serve a prendere velocità. Da non confondere con la fase " +
            "propulsiva, che continua anche dopo il picco finché si spinge.",
        ["tempo_picco_v_ecc"] =
            "Divide la discesa in due: fino a questo istante il carico prende velocità, da qui in poi l'atleta lo frena. " +
            "Durata della discesa meno questo tempo = durata della frenata.",
        ["spazio_picco_v"] =
            "È la strada fatta dall'inizio della salita fino al punto in cui la velocità è massima; lo spostamento concentrico è " +
            "invece quella di tutta la salita. Esempio: 420 mm con spostamento 700 mm vuol dire picco al 60% del movimento. Se, a " +
            "parità di carico, si sposta molto tra una ripetizione e l'altra, è cambiato il modo di spingere.",
        ["spazio_picco_v_ecc"] =
            "È la strada fatta scendendo prima di cominciare a frenare. Più il valore è vicino allo spazio totale della discesa, " +
            "più la frenata è concentrata negli ultimi centimetri.",

        // Accelerazione (solo discesa)
        ["acc_max_ecc"] =
            "Dice quanto ci si lascia andare nella discesa. 0 = velocità costante, 9,81 m/s² = caduta libera. Per la " +
            "salita non c'è una colonna corrispondente: l'accelerazione massima cade nello stesso istante della forza massima e si " +
            "ricava da lei (forza massima ÷ massa del sistema − 9,81), quindi ripeteva la stessa informazione.",
        ["tempo_acc_max_ecc"] =
            "Segna l'istante di massimo scarico: il momento in cui l'atleta sostiene meno il carico. È anche il punto da cui " +
            "parte la misura della RFD di frenata, che va dalla forza minima alla massima.",
        ["spazio_acc_max_ecc"] =
            "È la strada fatta fino all'istante di massimo scarico. Un valore piccolo vuol dire che ci si lascia andare subito, " +
            "uno grande che la discesa comincia controllata e accelera più in basso.",

        // Forza
        ["forza_max"] =
            "È il picco di forza applicato a tutto il sistema, peso compreso. Con il carico fermo la forza è uguale al peso; tutto " +
            "quello che c'è in più serve ad accelerare. Non è la forza massima dell'atleta (quella è stimata da F0 e 1RM): è la " +
            "più alta espressa in questa ripetizione, e cresce sia con il carico sia con l'impegno. Nei movimenti rapidi, come i " +
            "salti, il filtro a 10 Hz smussa il picco e il valore risulta un po' più basso di quello vero (nelle prove, dal 5 al " +
            "13% in meno rispetto a un filtro a 20 Hz): va bene per confrontare prove fatte con questo programma, non con una " +
            "pedana di forza.",
        ["forza_max_ecc"] =
            "In discesa la forza serve a trattenere il carico: sotto il peso lo si lascia scendere più in fretta, sopra il peso lo si " +
            "frena. Il valore massimo arriva di solito in fondo, all'inversione, e misura quanto è intensa la frenata. " +
            "Scendendo piano resta vicino al peso. Se la discesa comincia in volo, dopo un salto, misura l'atterraggio.",
        ["tempo_forza_max"] =
            "Negli esercizi che cominciano con la discesa è spesso vicino a 0: la forza è già alta all'uscita dal fondo, quando si " +
            "inverte il movimento. Se si parte da fermi, dice quanto tempo serve per arrivare al massimo. È anche il tempo usato " +
            "per calcolare l'RFD.",
        ["tempo_forza_max_ecc"] =
            "Confrontato con la durata della discesa dice quando arriva la frenata più forte: se coincide quasi con la fine, si frena " +
            "tutto in fondo; se arriva prima, la frenata è distribuita.",
        ["spazio_forza_max"] =
            "Indica il punto del movimento in cui si produce più forza: 0 mm vuol dire subito, all'uscita dal fondo. " +
            "Rapportato allo spostamento concentrico permette di confrontare atleti con altezze diverse.",
        ["spazio_forza_max_ecc"] =
            "Indica a che profondità la frenata è più forte. Vicino allo spazio totale della discesa vuol dire che si " +
            "frena sul fondo.",
        ["rfd_ecc"] =
            "Misura la capacità di passare in fretta dal lasciar scendere il carico al frenarlo. È la pendenza media della forza nel " +
            "tratto tra i due istanti, non la pendenza massima. Esempio: da 400 N a 1.200 N in 0,20 s = 4.000 N/s. Scendendo " +
            "piano la forza oscilla intorno al peso e la pendenza sarebbe casuale: per questo resta vuota se la forza massima non " +
            "arriva a 1,2 volte il peso. Nei salti consecutivi la discesa comincia in volo e il valore, molto alto, misura " +
            "l'atterraggio: non va confrontato con quello di una discesa controllata.",

        // Potenza
        ["potenza_max"] =
            "La potenza è forza per velocità: è bassa quando si va piano con molto carico e quando si va forte con pochissimo. Il " +
            "valore massimo è un solo istante e non arriva dopo il picco di velocità, perché da lì in poi calano sia la forza " +
            "sia la velocità. Comprende il lavoro fatto per sollevare il proprio corpo, se l'esercizio lo prevede.",
        ["potenza_max_ecc"] =
            "È la potenza che i muscoli assorbono, non quella che producono: forza con cui si trattiene il carico per velocità di " +
            "discesa. Cresce scendendo più in fretta e frenando più forte.",
        ["tempo_potenza_max"] =
            "Sta di solito tra il tempo alla forza massima e il tempo al picco di velocità, perché la potenza è il prodotto delle due.",
        ["tempo_potenza_max_ecc"] =
            "È l'istante in cui si assorbe più energia. Sta di solito tra il picco di velocità della discesa e la forza massima di " +
            "frenata.",
        ["spazio_potenza_max"] =
            "È la posizione in cui forza e velocità insieme rendono di più. Utile per capire in quale parte del movimento " +
            "lavorare per la potenza.",
        ["spazio_potenza_max_ecc"] =
            "È la profondità a cui si assorbe più energia. Un valore vicino al fondo indica una frenata tardiva e intensa.",

        // Spinta
        ["mpv"] =
            "Toglie dalla media l'eventuale frenata finale, che con i carichi leggeri abbassa la V media anche se l'atleta ha spinto " +
            "al massimo. Così carichi leggeri e pesanti si confrontano alla pari: per questo è la metrica principale predefinita, " +
            "usata per perdita, profili e stime. Nei salti è la media fino allo stacco, poco dopo il picco di velocità: " +
            "tra i due si spinge ancora, ma meno del peso, e quindi si rallenta già. Quando la percentuale propulsiva è 100 è la media di tutta la salita, cioè lo " +
            "stesso numero della V media.",
        ["percentuale_propulsiva"] =
            "Dice se c'è stata una frenata finale e quanto è durata. 100 = il carico si è fermato senza che l'atleta lo trattenesse: " +
            "è normale con carichi medi e pesanti e nelle salite lente, di solito quando la velocità media è sotto circa 0,8 m/s. Con carichi leggeri " +
            "scende anche al 70%. Nei salti è sempre 100, perché la salita finisce allo stacco. Durata propulsiva in secondi = durata × percentuale ÷ 100.",
        ["potenza_media_spinta"] =
            "È la potenza tenuta in media durante la spinta. A parità di carico segue da vicino la velocità; serve soprattutto a " +
            "confrontare carichi diversi, per vedere a quale si produce più potenza. " +
            "La forza media di spinta non ha una colonna: quando la spinta è tutta la salita è sempre uguale al peso del " +
            "sistema. Resta usata nel profilo forza-velocità.",
        ["rfd"] =
            "È la pendenza media della forza tra l'inizio della salita e il suo massimo, non la pendenza massima. Ha senso " +
            "soprattutto quando si parte da fermi (stacco, squat con pausa). Esempio: da 900 N a 1.500 N in 0,15 s = 4.000 N/s.",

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
            "riferimento può cambiare di qualche centimetro.",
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
            "È il tempo impiegato a scendere, dall'alto fino al fondo. La pausa in fondo è esclusa; una breve sosta a metà discesa è compresa. È il valore da controllare " +
            "quando si prescrive un ritmo, per esempio 3 secondi di discesa.",
        ["rapporto_ecc_conc"] =
            "Riassume il ritmo della ripetizione in un numero. Esempio: discesa di 2,0 s e salita di 0,8 s = 2,5. Durante la " +
            "serie cala se, con la fatica, la salita rallenta e la discesa resta uguale.",
        ["pausa"] =
            "È il tempo passato sotto la soglia di 0,05 m/s in fondo al movimento. Nel movimento continuo è brevissimo. " +
            "Non compare negli esercizi che cominciano con la salita, come lo stacco.",
        ["tempo_sotto_tensione"] =
            "È la somma delle parti della ripetizione e non comprende il tempo fermo in alto tra una ripetizione e l'altra. " +
            "Serve quando si programma il lavoro a tempo. Senza discesa è uguale alla durata della salita.",
        ["perdita"] =
            "Il riferimento è la velocità prevista dal profilo per quel carico, se c'è un profilo affidabile; altrimenti la ripetizione " +
            "più veloce fatta fino a quel momento nella serie. Esempio: riferimento 0,80 m/s e ripetizione a 0,68 m/s = 15%. " +
            "Le ripetizioni escluse non contano.",

        // Relative al peso
        ["forza_max_kg"] =
            "A parità di forza, chi pesa meno ha un valore più alto. Esempio: 1.500 N con 75 kg = 20 N/kg. Per lo stesso atleta, " +
            "nella stessa seduta, segue la forza massima; serve per confrontare atleti diversi o periodi con un peso diverso.",
        ["potenza_max_kg"] =
            "È utile soprattutto negli sport in cui si sposta il proprio corpo (corsa, salto). Per lo stesso atleta, nella stessa " +
            "seduta, segue la potenza massima; serve per confrontare atleti diversi o periodi con un peso diverso.",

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
