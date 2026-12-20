using System.Globalization;
using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Analysis.Metriche;

public enum GruppoMetrica { Basi, Velocita, Accelerazione, Forza, Potenza, Spinta, Ripetizione, RelativePeso, Stime, Profili }

/// <summary>
/// Quello che serve per leggere il valore di una metrica di ripetizione. Metrica è quella principale della serie: decide
/// quale velocità della salita si mostra (MPV o V media), perché senza frenata finale sono lo stesso numero.
/// </summary>
public sealed record ContestoMetrica(Ripetizione Ripetizione, double MassaCorporeaKg, double? Perdita,
    double PercentualeUnoRm, double RipetizioniRimaste, MetricaPrincipale Metrica);

/// <summary>Una metrica dell'elenco unico (§8). Valore è null per le voci «Come si misura» e per i profili.</summary>
public sealed record DefinizioneMetrica(string Id, string Nome, string Unita, GruppoMetrica Gruppo, string Spiegazione,
    string Formula, string DoveCompare, string? Affidabilita, string ComeLeggere, string Formato, bool Principale,
    Func<ContestoMetrica, double>? Valore)
{
    /// <summary>Spiegazione estesa, solo nella Guida (schermata e PDF).</summary>
    public string Dettagli { get; init; } = "";

    /// <summary>Calcolo sui numeri veri dei grafici della Guida, con il nome del grafico; vuoto dove non c'è un esempio.</summary>
    public string Esempio { get; init; } = "";

    public string Intestazione => Unita.Length == 0 ? Nome : $"{Nome} ({Unita})";
}

/// <summary>Elenco unico delle metriche: Storico, esportazioni, PDF e Guida si costruiscono da qui.</summary>
public static class CatalogoMetriche
{
    private const string DoveRip = "Storico, Excel e CSV";
    private const string DovePdf = "Storico, PDF della sessione, Excel e CSV";
    private const string SoloPrincipale = "; solo nelle serie che l'hanno come metrica principale";
    private const string DoveProfili = "Profili, PDF dell'atleta e del profilo, Excel";
    private const string Derivata =
        "Viene dall'accelerazione, cioè dalla derivata seconda della posizione filtrata a 10 Hz: è meno precisa delle " +
        "velocità. Confrontare valori dello stesso atleta e dello stesso esercizio.";

    /// <summary>Colonne di partenza della tabella di Allenamento; le altre si aggiungono con il pulsante Colonne….</summary>
    public static IReadOnlyList<string> PredefiniteAllenamento { get; } =
        ["mpv", "v_media", "v_picco", "ampiezza", "da_iniziale_ecc", "ampiezza_ecc", "durata", "durata_ecc", "potenza_media_spinta", "perdita"];

    public static IReadOnlyList<DefinizioneMetrica> Tutte { get; } = Costruisci();
    public static IReadOnlyList<DefinizioneMetrica> DiRipetizione { get; } = Tutte.Where(m => m.Valore is not null).ToList();
    public static IReadOnlyList<DefinizioneMetrica> Principali { get; } = DiRipetizione.Where(m => m.Principale).ToList();

    /// <summary>Falso solo per la velocità della salita che non è la metrica principale della serie.</summary>
    public static bool Mostrata(DefinizioneMetrica m, MetricaPrincipale metrica) => m.Id switch
    {
        "mpv" => metrica == MetricaPrincipale.Mpv,
        "v_media" => metrica == MetricaPrincipale.VelocitaMedia,
        _ => true,
    };

    public static string NomeGruppo(GruppoMetrica g) => g switch
    {
        GruppoMetrica.Basi => "Come si misura",
        GruppoMetrica.Velocita => "Velocità",
        GruppoMetrica.Accelerazione => "Accelerazione",
        GruppoMetrica.Forza => "Forza",
        GruppoMetrica.Potenza => "Potenza",
        GruppoMetrica.Spinta => "Spinta",
        GruppoMetrica.Ripetizione => "Ripetizione",
        GruppoMetrica.RelativePeso => "Relative al peso",
        GruppoMetrica.Stime => "Stime",
        _ => "Profili",
    };

    /// <summary>Metriche il cui nome, unità, spiegazione o formula contiene il testo (senza maiuscole né accenti).</summary>
    public static IEnumerable<DefinizioneMetrica> Cerca(string testo)
    {
        string t = testo.Trim();
        if (t.Length == 0) return Tutte;
        var confronto = CultureInfo.GetCultureInfo("it-IT").CompareInfo;
        const CompareOptions opzioni = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
        return Tutte.Where(m => new[] { m.Nome, m.Unita, m.Spiegazione, m.Dettagli, m.Formula, NomeGruppo(m.Gruppo) }
            .Any(campo => confronto.IndexOf(campo, t, opzioni) >= 0));
    }

    /// <summary>Nome con la fase: "Durata concentrica", "Spostamento eccentrico", "Tempo al picco di V in concentrica".</summary>
    private static string ConFase(string nome, bool discesa)
    {
        string fase = discesa ? "eccentric" : "concentric";
        if (nome.StartsWith("Tempo ", StringComparison.Ordinal) || nome.StartsWith("Spazio ", StringComparison.Ordinal))
            return $"{nome} in {fase}a";
        return $"{nome} {fase}{(nome == "Spostamento" ? "o" : "a")}";
    }

    private static double SuMassa(double valore, double massa) => massa > 0 ? valore / massa : double.NaN;

    private static List<DefinizioneMetrica> Costruisci()
    {
        var l = new List<DefinizioneMetrica>();

        // Come si misura (senza valore di ripetizione)
        void Base(string id, string nome, string spiegazione, string formula, string leggere) =>
            l.Add(new(id, nome, "", GruppoMetrica.Basi, spiegazione, formula, "in tutte le misure", null, leggere, "0", false, null));
        Base("base_segnale", "Dal filo ai numeri", "Come si passa dalla posizione del filo a velocità e accelerazione.",
            "posizione riportata a 1000 valori al secondo → filtro passa-basso Butterworth a 10 Hz, senza ritardo → velocità = " +
            "variazione della posizione ÷ tempo → accelerazione = variazione della velocità ÷ tempo",
            "Fidarsi prima di spazi, tempi e velocità; usare forza, potenza e RFD per confronti sullo stesso atleta ed esercizio.");
        Base("base_fasi", "Salita e discesa", "Dove cominciano e finiscono le fasi di una ripetizione.",
            "tratto nello stesso verso con velocità di almeno 0,05 m/s; le soste fino a 0,10 s non lo interrompono. Vale se " +
            "dura almeno 0,15 s e raggiunge lo spostamento minimo dell'esercizio. Nei salti la salita finisce allo stacco",
            "Se una ripetizione corta non viene contata, abbassare lo spostamento minimo dell'esercizio.");
        Base("base_massa", "Massa del sistema e forza", "Quanta massa si sposta davvero: serve per forza e potenza.",
            "massa m = carico + quota dell'esercizio × massa corporea; forza F = m · (a + 9,81); potenza P = F · v",
            "Aggiornare la massa corporea a ogni sessione: da lei dipendono forza e potenza.");
        Base("base_propulsiva", "Fase propulsiva", "La parte della salita in cui l'atleta spinge il carico.",
            "dall'inizio della salita al primo istante, dopo il picco di velocità, in cui a < −9,81 m/s²; se non succede mai, tutta " +
            "la salita",
            "Percentuale propulsiva 100 = nessuna frenata finale: normale con carichi medi e pesanti e nelle salite lente.");

        // Misura di fase, salita e discesa una accanto all'altra. leggereDiscesa: come leggerla in discesa, se diverso.
        void Fase(string id, string nome, string unita, GruppoMetrica g, string spiegazione, string formula, string leggere,
            string formato, bool principaleSalita, bool principaleDiscesa, Func<MisureFase, double> valore,
            string? leggereDiscesa = null)
        {
            l.Add(new(id, ConFase(nome, discesa: false), unita, g, $"Salita (concentrica): {spiegazione}", formula,
                principaleSalita ? DovePdf : DoveRip, null, leggere, formato, principaleSalita, c => valore(c.Ripetizione.Concentrica)));
            l.Add(new(id + "_ecc", ConFase(nome, discesa: true), unita, g, $"Discesa (eccentrica): {spiegazione}", formula,
                principaleDiscesa ? DovePdf : DoveRip, null, leggereDiscesa ?? leggere, formato, principaleDiscesa,
                c => c.Ripetizione.Eccentrica is { } e ? valore(e) : double.NaN));
        }

        // Misura da accelerazione, salita e discesa. In discesa forza e potenza sono quelle con cui si frena.
        // soloDiscesa: l'accelerazione, verso il basso; in salita ripeteva la forza massima (a = F/m − g, stesso istante).
        void Dinamica(string id, string nome, string unita, GruppoMetrica g, string spiegazione, string formula,
            string leggere, string formato, bool principaleSalita, Func<MisureDinamiche, double> valore,
            string leggereDiscesa, bool soloDiscesa = false)
        {
            if (!soloDiscesa) l.Add(new(id, ConFase(nome, discesa: false), unita, g, $"Salita (concentrica): {spiegazione}", formula,
                principaleSalita ? DovePdf : DoveRip, Derivata, leggere, formato, principaleSalita,
                c => c.Ripetizione.DinamicaConcentrica is { } d ? valore(d) : double.NaN));
            l.Add(new(id + "_ecc", ConFase(nome, discesa: true), unita, g,
                $"Discesa (eccentrica){(soloDiscesa ? "" : ", in frenata")}: {spiegazione}", formula, DoveRip, Derivata,
                leggereDiscesa, formato, false,
                c => c.Ripetizione.DinamicaEccentrica is { } d ? valore(d) : double.NaN));
        }

        // Velocità
        Fase("v_media", "V media", "m/s", GruppoMetrica.Velocita, "velocità media su tutta la fase.",
            "media della velocità istante per istante dall'inizio alla fine della fase",
            "Più alta = più veloce. Cala quando il carico sale o arriva la fatica.", "0.00", true, true,
            f => f.VelocitaMediaMs, leggereDiscesa: "Più bassa = discesa più lenta e controllata.");
        // la V media della salita c'è solo nelle serie che la usano come metrica principale: nelle altre c'è l'MPV
        int vMedia = l.FindIndex(m => m.Id == "v_media");
        l[vMedia] = l[vMedia] with
        {
            DoveCompare = DovePdf + SoloPrincipale,
            Valore = c => c.Metrica == MetricaPrincipale.VelocitaMedia ? c.Ripetizione.Concentrica.VelocitaMediaMs : double.NaN,
        };
        Fase("v_picco", "V picco", "m/s", GruppoMetrica.Velocita, "velocità più alta raggiunta nella fase.",
            "massimo della velocità nella fase", "Indica l'esplosività; è più variabile della media.", "0.00", true, true,
            f => f.VelocitaPiccoMs, leggereDiscesa: "Molto più alta della media = carico lasciato cadere e poi frenato di colpo.");
        Fase("tempo_picco_v", "Tempo al picco di V", "s", GruppoMetrica.Velocita,
            "quanto tempo dopo l'inizio della fase si raggiunge la velocità più alta.",
            "istante del picco di velocità − inizio della fase",
            "Più breve = si arriva prima alla massima velocità.", "0.00", true, false, f => f.TempoAlPiccoS,
            leggereDiscesa: "Dice quando la discesa smette di accelerare e si comincia a frenare.");
        Fase("spazio_picco_v", "Spazio al picco di V", "mm", GruppoMetrica.Velocita,
            "quanta strada si è fatta quando si raggiunge la velocità più alta.",
            "distanza tra la posizione al picco di velocità e quella d'inizio fase",
            "Confrontato con lo spostamento totale della fase dice in che punto del movimento si è più veloci.", "0", true, false,
            f => f.PosizionePiccoMm);

        // Accelerazione (solo discesa, verso il basso)
        Dinamica("acc_max", "Accelerazione massima", "m/s²", GruppoMetrica.Accelerazione,
            "accelerazione più alta nel verso della fase.", "massimo dell'accelerazione nella fase",
            "Picchi isolati molto alti possono essere disturbi del segnale.", "0.0", false, d => d.AccelerazioneMaxMs2,
            "Alta = il carico prende velocità verso il basso in fretta. Picchi isolati possono essere disturbi.",
            soloDiscesa: true);
        Dinamica("tempo_acc_max", "Tempo all'accelerazione massima", "s", GruppoMetrica.Accelerazione,
            "quando si raggiunge l'accelerazione più alta.", "istante dell'accelerazione massima − inizio della fase",
            "Di solito è vicino all'inizio della salita.", "0.00", false, d => d.TempoAccelerazioneMaxS,
            "Di solito è vicino all'inizio della discesa.", soloDiscesa: true);
        Dinamica("spazio_acc_max", "Spazio all'accelerazione massima", "mm", GruppoMetrica.Accelerazione,
            "strada fatta quando l'accelerazione è massima.", "distanza dall'inizio della fase a quell'istante",
            "Dice in che punto del movimento si spinge di più.", "0", false, d => d.SpazioAccelerazioneMaxMm,
            "Dice in che punto la discesa prende velocità più in fretta.", soloDiscesa: true);

        // Forza
        Dinamica("forza_max", "Forza massima", "N", GruppoMetrica.Forza,
            "forza più alta esercitata nella fase.",
            "massimo di F = m · (a + g), con m = carico + quota della massa corporea e a nel verso della salita",
            "A parità di carico, più alta = più accelerazione impressa al carico.", "0", true, d => d.ForzaMaxN,
            "È la frenata più forte, di solito alla fine della discesa per invertire il movimento.");
        Dinamica("tempo_forza_max", "Tempo alla forza massima", "s", GruppoMetrica.Forza,
            "quando si raggiunge la forza più alta.", "istante della forza massima − inizio della fase",
            "Più breve = forza espressa prima.", "0.00", false, d => d.TempoForzaMaxS,
            "Di solito verso la fine della discesa, quando si frena per risalire.");
        Dinamica("spazio_forza_max", "Spazio alla forza massima", "mm", GruppoMetrica.Forza,
            "strada fatta quando la forza è massima.", "distanza dall'inizio della fase a quell'istante",
            "Dice in che punto del movimento si esprime più forza.", "0", false, d => d.SpazioForzaMaxMm,
            "Dice in che punto della discesa si frena di più.");

        // Potenza
        Dinamica("potenza_max", "Potenza massima", "W", GruppoMetrica.Potenza,
            "potenza più alta nella fase.", "massimo di P = F · v nella fase",
            "Utile per trovare il carico a cui si esprime più potenza.", "0", false, d => d.PotenzaMaxW,
            "Potenza di frenata più alta: più alta = frenata più brusca.");
        Dinamica("tempo_potenza_max", "Tempo alla potenza massima", "s", GruppoMetrica.Potenza,
            "quando si raggiunge la potenza più alta.", "istante della potenza massima − inizio della fase",
            "Più breve = potenza espressa prima.", "0.00", false, d => d.TempoPotenzaMaxS,
            "Dice quando la frenata è più intensa.");
        Dinamica("spazio_potenza_max", "Spazio alla potenza massima", "mm", GruppoMetrica.Potenza,
            "strada fatta quando la potenza è massima.", "distanza dall'inizio della fase a quell'istante",
            "Dice in che punto del movimento si è più potenti.", "0", false, d => d.SpazioPotenzaMaxMm,
            "Dice in che punto della discesa la frenata è più intensa.");

        // Spinta (solo salita)
        l.Add(new("mpv", "MPV", "m/s", GruppoMetrica.Spinta,
            "Velocità media propulsiva: la velocità media solo nella parte di spinta della salita.",
            "media della velocità istante per istante sulla fase propulsiva", DovePdf + SoloPrincipale, null,
            "Più alta = più veloce. A parità di carico, se cala nella serie c'è fatica; se sale tra una seduta e l'altra si è " +
            "migliorati.", "0.00", true,
            c => c.Metrica == MetricaPrincipale.Mpv ? c.Ripetizione.Propulsiva.MpvMs : double.NaN));
        l.Add(new("percentuale_propulsiva", "Percentuale propulsiva", "%", GruppoMetrica.Spinta,
            "Quanta parte della salita è spinta; il resto è frenata finale.",
            "durata della fase propulsiva ÷ durata della salita × 100", DovePdf, null,
            "100 = si è spinto fino in fondo. Più bassa = salita veloce, frenata prima della fine.", "0",
            true, c => c.Ripetizione.Propulsiva.PercentualePropulsiva * 100));
        l.Add(new("potenza_media_spinta", "Potenza media di spinta", "W", GruppoMetrica.Spinta,
            "Potenza media nella sola parte di spinta.", "media di P = F · v sulla fase propulsiva", DovePdf, Derivata,
            "È la potenza da guardare per confrontare carichi e sedute.", "0", true,
            c => c.Ripetizione.Propulsiva.PotenzaMediaW));
        l.Add(new("rfd", "RFD", "N/s", GruppoMetrica.Spinta,
            "Rate of force development: quanto in fretta cresce la forza all'inizio della salita.",
            "(forza massima − forza all'inizio della salita) ÷ tempo alla forza massima", DovePdf, Derivata,
            "Più alta = forza espressa più rapidamente. Vuota se la forza massima arriva prima di 0,1 s: con i carichi " +
            "succede spesso, perché la forza è già alta all'uscita dal fondo. Molto sensibile al disturbo del segnale.",
            "0", true, c => c.Ripetizione.DinamicaConcentrica?.RfdNs ?? double.NaN));
        l.Add(new("rfd_ecc", "RFD di frenata", "N/s", GruppoMetrica.Forza,
            "Quanto in fretta cresce la forza mentre si frena la discesa, dal momento di forza minima (scarico) alla forza " +
            "massima che segue.",
            "(forza massima dopo la minima − forza minima della discesa) ÷ tempo tra le due", DovePdf, Derivata,
            "Più alta = frenata più rapida. Più stabile dell'RFD della salita perché misurata su un intervallo più lungo; " +
            "vuota nelle discese lente (forza massima sotto 1,2 volte il peso), se tra minimo e massimo passano meno di 0,1 s e " +
            "nelle ripetizioni senza discesa.", "0", true,
            c => c.Ripetizione.DinamicaEccentrica?.RfdNs ?? double.NaN));

        // Ripetizione
        Fase("ampiezza", "Spostamento", "mm", GruppoMetrica.Ripetizione, "distanza percorsa dal filo nella fase.",
            "|posizione a fine fase − posizione a inizio fase|", "Controlla che il movimento sia completo e sempre uguale.",
            "0", true, true, f => f.AmpiezzaMm,
            leggereDiscesa: "Di solito è simile a quello concentrico: se è molto diverso, la ripetizione potrebbe essere incompleta.");
        int totale = l.FindIndex(m => m.Id == "ampiezza_ecc");
        l[totale] = l[totale] with { Nome = "Spostamento eccentrico totale" };
        l.Insert(totale, new("da_iniziale_ecc", "Spostamento eccentrico dalla posizione iniziale", "mm", GruppoMetrica.Ripetizione,
            "Discesa (eccentrica): dalla posizione iniziale (nello squat, in piedi) al punto più basso, cioè la profondità.",
            "posizione all'inizio della prima discesa della serie − posizione nel punto più basso", DovePdf, null,
            "È la misura da guardare per confrontare serie ed esercizi: la forza dipende dall'angolo, e quindi dalla profondità.", "0",
            true, c => c.Ripetizione.EccentricoDaInizialeMm));
        l.Add(new("parziale_ecc", "Spostamento eccentrico parziale", "mm", GruppoMetrica.Ripetizione,
            "Discesa (eccentrica): la parte fatta sopra la posizione iniziale, quando si parte sulle punte o da un salto.",
            "spostamento eccentrico totale − spostamento eccentrico dalla posizione iniziale", DoveRip, null,
            "Vicino a 0 = discesa cominciata dalla posizione iniziale. Positivo = cominciata più in alto, negativo = più in basso.", "0",
            false, c => c.Ripetizione.EccentricoParzialeMm));
        l.Add(new("oltre_iniziale", "Spostamento concentrico oltre la posizione iniziale", "mm", GruppoMetrica.Ripetizione,
            "Salita (concentrica): quanto si sale oltre la posizione iniziale, andando sulle punte o saltando.",
            "posizione nel punto più alto − posizione all'inizio della prima discesa della serie", DoveRip, null,
            "Vicino a 0 = ritorno alla posizione iniziale. Positivo = punte o salto, negativo = salita incompleta.", "0",
            false, c => c.Ripetizione.ConcentricoOltreInizialeMm));
        Fase("durata", "Durata", "s", GruppoMetrica.Ripetizione, "quanto dura la fase.", "fine della fase − inizio della fase",
            "Più breve = salita più veloce.", "0.00", true, true, f => f.DurataS,
            leggereDiscesa: "Più lunga = discesa più controllata.");
        l.Add(new("rapporto_ecc_conc", "Ecc./Conc.", "", GruppoMetrica.Ripetizione,
            "Quante volte la discesa dura più della salita.", "durata della discesa ÷ durata della salita", DovePdf, null,
            "Sopra 1 la discesa è più lenta della salita.", "0.0", true, c => MisureEccentriche.RapportoTempi(c.Ripetizione)));
        l.Add(new("pausa", "Pausa", "s", GruppoMetrica.Ripetizione,
            "Tempo fermo tra la fine della discesa e l'inizio della salita.",
            "inizio della salita − fine della discesa; solo se la discesa viene prima", DoveRip, null,
            "Una pausa lunga riduce il rimbalzo elastico.", "0.00", false, c => MisureRipetizione.Pausa(c.Ripetizione)));
        l.Add(new("tempo_sotto_tensione", "Tempo sotto tensione", "s", GruppoMetrica.Ripetizione,
            "Tempo totale in cui i muscoli lavorano nella ripetizione.", "discesa + pausa + salita", DoveRip, null,
            "Più lungo = più lavoro per ripetizione a parità di carico.", "0.00", false,
            c => MisureRipetizione.TempoSottoTensione(c.Ripetizione)));
        l.Add(new("perdita", "Perdita", "%", GruppoMetrica.Ripetizione,
            "Quanto la ripetizione è più lenta del riferimento della serie, per la metrica principale.",
            "(riferimento − velocità) ÷ riferimento × 100, 0 se più veloce", DovePdf, null,
            "Quando supera la soglia la serie si ferma: indica la fatica.", "0", true,
            c => c.Perdita is { } p ? Math.Max(0, p) * 100 : double.NaN));

        // Relative al peso (salita)
        void Relativa(string id, string nome, string unita, string base_, Func<MisureDinamiche, double> valore) =>
            l.Add(new(id, nome, unita, GruppoMetrica.RelativePeso,
                $"{base_} della salita divisa per la massa corporea della sessione.", $"{base_} ÷ massa corporea", DoveRip,
                Derivata, "Permette di confrontare atleti di peso diverso.", "0.0", false,
                c => c.Ripetizione.DinamicaConcentrica is { } d ? SuMassa(valore(d), c.MassaCorporeaKg) : double.NaN));
        Relativa("forza_max_kg", "Forza massima concentrica relativa", "N/kg", "Forza massima", d => d.ForzaMaxN);
        Relativa("potenza_max_kg", "Potenza massima concentrica relativa", "W/kg", "Potenza massima", d => d.PotenzaMaxW);

        // Stime
        l.Add(new("percentuale_1rm", "% 1RM stimata", "%", GruppoMetrica.Stime,
            "A che percentuale del massimale corrisponde la velocità di questa ripetizione, secondo l'ultimo profilo.",
            "carico previsto dalla retta carico-velocità per questa velocità ÷ 1RM × 100", DoveRip, null,
            "Manca se l'atleta non ha un profilo per l'esercizio. Cambia quando si crea un profilo nuovo.", "0",
            false, c => c.PercentualeUnoRm));
        l.Add(new("ripetizioni_rimaste", "Ripetizioni rimaste", "", GruppoMetrica.Stime,
            "Quante ripetizioni si potrebbero ancora fare prima di arrivare alla velocità minima (MVT).",
            "(velocità − MVT) ÷ calo medio per ripetizione dalla prima valida", DoveRip, null,
            "Stima grezza: compare dalla terza ripetizione valida e suppone che la velocità cali sempre allo stesso modo.",
            "0.0", false, c => c.RipetizioniRimaste));

        // Profili (senza valore di ripetizione)
        void Profilo(string id, string nome, string unita, string spiegazione, string formula, string leggere) =>
            l.Add(new(id, nome, unita, GruppoMetrica.Profili, spiegazione, formula, DoveProfili, null, leggere, "0.00", false, null));
        Profilo("uno_rm", "1RM stimato", "kg", "Carico massimo sollevabile una volta, senza doverlo provare.",
            "carico a cui la retta carico-velocità arriva al MVT", "Affidabile se R² è almeno 0,90 e i carichi provati sono vari.");
        Profilo("mvt", "MVT", "m/s", "Velocità a cui di solito arriva l'ultima ripetizione possibile.",
            "valore dell'esercizio nelle impostazioni", "Serve a stimare 1RM e ripetizioni rimaste.");
        Profilo("r2", "R²", "", "Quanto i punti stanno sulla retta, da 0 a 1.", "coefficiente di determinazione della retta",
            "Sotto 0,90 il profilo è poco affidabile.");
        Profilo("f0", "F0", "N", "Forza massima teorica a velocità zero.", "intercetta della retta forza-velocità",
            "Più alta = più forza massima.");
        Profilo("v0", "V0", "m/s", "Velocità massima teorica senza carico.", "punto in cui la retta forza-velocità arriva a forza zero",
            "Più alta = più rapidità.");
        Profilo("pmax", "Pmax", "W", "Potenza più alta che l'atleta può esprimere.", "F0 · V0 ÷ 4",
            "Confrontata nel tempo dice se l'allenamento migliora la potenza.");
        Profilo("sfv", "Sfv", "N·s/m", "Pendenza della retta forza-velocità.", "−F0 ÷ V0",
            "Più ripida = profilo più orientato alla forza, meno ripida = alla velocità.");
        Profilo("carico_ottimale", "Carico ottimale", "kg", "Carico a cui si raggiunge Pmax.",
            "carico per cui la velocità prevista è V0 ÷ 2", "È il carico consigliato per allenare la potenza.");
        Profilo("zone", "Zone", "", "Velocità attesa a ogni percentuale dell'1RM, dal 40% al 100%.",
            "velocità prevista dalla retta carico-velocità al carico pari a percentuale × 1RM",
            "Aiutano a scegliere il carico guardando la velocità.");
        return l.Select(m => m with
        {
            Dettagli = TestiGuida.Dettagli(m.Id),
            Esempio = FigureGuida.Esempio(m.Id),
            DoveCompare = m.Valore is null ? m.DoveCompare
                : (PredefiniteAllenamento.Contains(m.Id) ? "Allenamento, " : "Allenamento (a scelta), ") + m.DoveCompare,
        }).ToList();
    }
}
