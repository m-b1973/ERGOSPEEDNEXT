using System.Globalization;
using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Analysis.Metriche;

public enum GruppoMetrica { Velocita, Accelerazione, Forza, Potenza, LavoroImpulso, Spinta, Ripetizione, RelativePeso, Stime, Profili }

/// <summary>Quello che serve per leggere il valore di una metrica di ripetizione.</summary>
public sealed record ContestoMetrica(Ripetizione Ripetizione, double MassaCorporeaKg, double? Perdita,
    double PercentualeUnoRm, double RipetizioniRimaste);

/// <summary>Una metrica dell'elenco unico (§8). Valore è null per le metriche di profilo.</summary>
public sealed record DefinizioneMetrica(string Id, string Nome, string Unita, GruppoMetrica Gruppo, string Spiegazione,
    string Formula, string DoveCompare, string? Affidabilita, string ComeLeggere, string Formato, bool Principale,
    Func<ContestoMetrica, double>? Valore)
{
    public string Intestazione => Unita.Length == 0 ? Nome : $"{Nome} ({Unita})";
}

/// <summary>Elenco unico delle metriche: Storico, esportazioni, PDF e Guida si costruiscono da qui.</summary>
public static class CatalogoMetriche
{
    private const string DoveRip = "Storico, Excel e CSV";
    private const string DovePdf = "Storico, PDF della sessione, Excel e CSV";
    private const string DoveProfili = "Profili, PDF dell'atleta e del profilo, Excel";
    private const string Derivata =
        "Viene dall'accelerazione, cioè dalla derivata seconda della posizione filtrata a 10 Hz: è meno precisa delle " +
        "velocità. Confrontare valori dello stesso atleta e dello stesso esercizio.";

    public static IReadOnlyList<DefinizioneMetrica> Tutte { get; } = Costruisci();
    public static IReadOnlyList<DefinizioneMetrica> DiRipetizione { get; } = Tutte.Where(m => m.Valore is not null).ToList();
    public static IReadOnlyList<DefinizioneMetrica> Principali { get; } = DiRipetizione.Where(m => m.Principale).ToList();

    public static string NomeGruppo(GruppoMetrica g) => g switch
    {
        GruppoMetrica.Velocita => "Velocità",
        GruppoMetrica.Accelerazione => "Accelerazione",
        GruppoMetrica.Forza => "Forza",
        GruppoMetrica.Potenza => "Potenza",
        GruppoMetrica.LavoroImpulso => "Lavoro e impulso",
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
        return Tutte.Where(m => new[] { m.Nome, m.Unita, m.Spiegazione, m.Formula, NomeGruppo(m.Gruppo) }
            .Any(campo => confronto.IndexOf(campo, t, opzioni) >= 0));
    }

    private static string Discesa(string nome) =>
        nome.StartsWith("V ", StringComparison.Ordinal) ? "Ecc. " + nome : "Ecc. " + char.ToLowerInvariant(nome[0]) + nome[1..];

    private static double SuMassa(double valore, double massa) => massa > 0 ? valore / massa : double.NaN;

    private static List<DefinizioneMetrica> Costruisci()
    {
        var l = new List<DefinizioneMetrica>();

        // Misura di fase, salita e discesa una accanto all'altra.
        void Fase(string id, string nome, string unita, GruppoMetrica g, string spiegazione, string formula, string leggere,
            string formato, bool principaleSalita, bool principaleDiscesa, Func<MisureFase, double> valore)
        {
            l.Add(new(id, nome, unita, g, $"Salita (concentrica): {spiegazione}", formula, principaleSalita ? DovePdf : DoveRip,
                null, leggere, formato, principaleSalita, c => valore(c.Ripetizione.Concentrica)));
            l.Add(new(id + "_ecc", Discesa(nome), unita, g, $"Discesa (eccentrica): {spiegazione}", formula,
                principaleDiscesa ? DovePdf : DoveRip, null, leggere, formato, principaleDiscesa,
                c => c.Ripetizione.Eccentrica is { } e ? valore(e) : double.NaN));
        }

        // Misura da accelerazione, salita e discesa.
        void Dinamica(string id, string nome, string unita, GruppoMetrica g, string spiegazione, string formula,
            string leggere, string formato, bool principaleSalita, Func<MisureDinamiche, double> valore)
        {
            l.Add(new(id, nome, unita, g, $"Salita (concentrica): {spiegazione}", formula, principaleSalita ? DovePdf : DoveRip,
                Derivata, leggere, formato, principaleSalita,
                c => c.Ripetizione.DinamicaConcentrica is { } d ? valore(d) : double.NaN));
            l.Add(new(id + "_ecc", Discesa(nome), unita, g,
                $"Discesa (eccentrica), in frenata: {spiegazione}", formula, DoveRip, Derivata, leggere, formato, false,
                c => c.Ripetizione.DinamicaEccentrica is { } d ? valore(d) : double.NaN));
        }

        // Velocità
        Fase("v_media", "V media", "m/s", GruppoMetrica.Velocita, "velocità media su tutta la fase.",
            "media della velocità istante per istante dall'inizio alla fine della fase",
            "Più alta = più veloce. In salita cala quando il carico sale o arriva la fatica.", "0.00", true, true,
            f => f.VelocitaMediaMs);
        Fase("v_picco", "V picco", "m/s", GruppoMetrica.Velocita, "velocità più alta raggiunta nella fase.",
            "massimo della velocità nella fase", "Indica l'esplosività; è più variabile della media.", "0.00", true, true,
            f => f.VelocitaPiccoMs);
        Fase("tempo_picco_v", "Tempo al picco di V", "s", GruppoMetrica.Velocita,
            "quanto tempo dopo l'inizio della fase si raggiunge la velocità più alta.",
            "istante del picco di velocità − inizio della fase",
            "Più breve = si arriva prima alla massima velocità.", "0.00", true, false, f => f.TempoAlPiccoS);
        Fase("spazio_picco_v", "Spazio al picco di V", "mm", GruppoMetrica.Velocita,
            "quanta strada si è fatta quando si raggiunge la velocità più alta.",
            "distanza tra la posizione al picco di velocità e quella d'inizio fase",
            "Confrontato con l'ampiezza dice in che punto del movimento si è più veloci.", "0", true, false,
            f => f.PosizionePiccoMm);

        // Accelerazione
        Dinamica("acc_media", "Media di accelerazione", "m/s²", GruppoMetrica.Accelerazione,
            "quanto in fretta si arriva alla velocità più alta.", "velocità di picco ÷ tempo al picco",
            "Più alta = partenza più rapida.", "0.0", false, d => d.AccelerazioneMediaMs2);
        Dinamica("acc_max", "Accelerazione massima", "m/s²", GruppoMetrica.Accelerazione,
            "accelerazione più alta nel verso della fase.", "massimo dell'accelerazione nella fase",
            "Picchi isolati molto alti possono essere disturbi del segnale.", "0.0", false, d => d.AccelerazioneMaxMs2);
        Dinamica("tempo_acc_max", "Tempo all'accelerazione massima", "s", GruppoMetrica.Accelerazione,
            "quando si raggiunge l'accelerazione più alta.", "istante dell'accelerazione massima − inizio della fase",
            "Di solito è vicino all'inizio della salita.", "0.00", false, d => d.TempoAccelerazioneMaxS);
        Dinamica("spazio_acc_max", "Spazio all'accelerazione massima", "mm", GruppoMetrica.Accelerazione,
            "strada fatta quando l'accelerazione è massima.", "distanza dall'inizio della fase a quell'istante",
            "Dice in che punto del movimento si spinge di più.", "0", false, d => d.SpazioAccelerazioneMaxMm);

        // Forza
        Dinamica("forza_media", "Forza media della fase", "N", GruppoMetrica.Forza,
            "forza media esercitata sul carico su tutta la fase.",
            "F = m · (a + g) istante per istante, con m = carico + quota della massa corporea e a nel verso della salita; poi la media",
            "A parità di carico, più alta = più accelerazione impressa.", "0", false, d => d.ForzaMediaN);
        Dinamica("forza_max", "Forza massima", "N", GruppoMetrica.Forza,
            "forza più alta esercitata nella fase.", "massimo di F = m · (a + g) nella fase",
            "In discesa è la frenata più forte, di solito alla fine della discesa.", "0", true, d => d.ForzaMaxN);
        Dinamica("tempo_forza_max", "Tempo alla forza massima", "s", GruppoMetrica.Forza,
            "quando si raggiunge la forza più alta.", "istante della forza massima − inizio della fase",
            "Più breve in salita = forza espressa prima.", "0.00", false, d => d.TempoForzaMaxS);
        Dinamica("spazio_forza_max", "Spazio alla forza massima", "mm", GruppoMetrica.Forza,
            "strada fatta quando la forza è massima.", "distanza dall'inizio della fase a quell'istante",
            "Dice in che punto del movimento si esprime più forza.", "0", false, d => d.SpazioForzaMaxMm);

        // Potenza
        Dinamica("potenza_media", "Potenza media della fase", "W", GruppoMetrica.Potenza,
            "potenza media su tutta la fase.", "P = F · v istante per istante, poi la media",
            "Diversa dalla potenza media di spinta, che si ferma alla fine della spinta.", "0", false, d => d.PotenzaMediaW);
        Dinamica("potenza_max", "Potenza massima", "W", GruppoMetrica.Potenza,
            "potenza più alta nella fase.", "massimo di P = F · v nella fase",
            "Utile per trovare il carico a cui si esprime più potenza.", "0", false, d => d.PotenzaMaxW);
        Dinamica("tempo_potenza_max", "Tempo alla potenza massima", "s", GruppoMetrica.Potenza,
            "quando si raggiunge la potenza più alta.", "istante della potenza massima − inizio della fase",
            "Più breve = potenza espressa prima.", "0.00", false, d => d.TempoPotenzaMaxS);
        Dinamica("spazio_potenza_max", "Spazio alla potenza massima", "mm", GruppoMetrica.Potenza,
            "strada fatta quando la potenza è massima.", "distanza dall'inizio della fase a quell'istante",
            "Dice in che punto del movimento si è più potenti.", "0", false, d => d.SpazioPotenzaMaxMm);

        // Lavoro e impulso
        Dinamica("lavoro", "Lavoro", "J", GruppoMetrica.LavoroImpulso,
            "energia spesa per spostare il carico nella fase.", "somma di P · dt sulla fase",
            "Circa peso spostato × altezza: cresce con carico e ampiezza.", "0", false, d => d.LavoroJ);
        Dinamica("impulso", "Impulso", "N·s", GruppoMetrica.LavoroImpulso,
            "forza applicata moltiplicata per il tempo in cui la si applica.", "somma di F · dt sulla fase",
            "Cresce con la forza e con la durata della fase.", "0", false, d => d.ImpulsoNs);

        // Spinta (solo salita)
        l.Add(new("durata_propulsiva", "Durata propulsiva", "s", GruppoMetrica.Spinta,
            "Parte della salita in cui si spinge davvero: finisce quando il carico rallenta più della gravità (accelerazione sotto −9,81 m/s²).",
            "dall'inizio della salita al primo istante dopo il picco di velocità con a < −g", DovePdf, null,
            "Diversa dalla durata: la parte finale in cui il carico prosegue per inerzia non conta.", "0.00", true,
            c => c.Ripetizione.Propulsiva.DurataPropulsivaS));
        l.Add(new("percentuale_propulsiva", "Percentuale propulsiva", "%", GruppoMetrica.Spinta,
            "Quanta parte della salita è spinta.", "durata propulsiva ÷ durata della salita × 100", DoveRip, null,
            "Con carichi leggeri è più bassa perché il carico prosegue per inerzia.", "0",
            false, c => c.Ripetizione.Propulsiva.PercentualePropulsiva * 100));
        l.Add(new("mpv", "MPV", "m/s", GruppoMetrica.Spinta,
            "Velocità media propulsiva: la velocità media solo nella parte di spinta della salita.",
            "media della velocità sulla fase propulsiva", DovePdf, null,
            "È la metrica più usata per stimare il carico e la fatica; diversa dalla V media che comprende l'inerzia finale.",
            "0.00", true, c => c.Ripetizione.Propulsiva.MpvMs));
        l.Add(new("forza_media_spinta", "Forza media di spinta", "N", GruppoMetrica.Spinta,
            "Forza media nella sola parte di spinta.", "media di F = m · (a + g) sulla fase propulsiva", DoveRip, Derivata,
            "Usata nel profilo forza-velocità.", "0", false, c => c.Ripetizione.Propulsiva.ForzaMediaN));
        l.Add(new("potenza_media_spinta", "Potenza media di spinta", "W", GruppoMetrica.Spinta,
            "Potenza media nella sola parte di spinta.", "media di P = F · v sulla fase propulsiva", DovePdf, Derivata,
            "Era la colonna \"Potenza\". Diversa dalla potenza media, che comprende tutta la salita.", "0", true,
            c => c.Ripetizione.Propulsiva.PotenzaMediaW));
        l.Add(new("potenza_picco_spinta", "Potenza di picco di spinta", "W", GruppoMetrica.Spinta,
            "Potenza più alta nella parte di spinta.", "massimo di P = F · v sulla fase propulsiva", DoveRip, Derivata,
            "Di solito coincide con la potenza massima della salita.", "0", false,
            c => c.Ripetizione.Propulsiva.PotenzaPiccoW));
        l.Add(new("rfd", "RFD", "N/s", GruppoMetrica.Spinta,
            "Rate of force development: quanto in fretta cresce la forza all'inizio della salita.",
            "(forza massima − forza all'inizio della salita) ÷ tempo alla forza massima", DoveRip, Derivata,
            "Più alta = forza espressa più rapidamente. Molto sensibile al disturbo del segnale.", "0", false,
            c => c.Ripetizione.DinamicaConcentrica?.RfdNs ?? double.NaN));

        // Ripetizione
        Fase("ampiezza", "Ampiezza", "mm", GruppoMetrica.Ripetizione, "distanza percorsa dal filo nella fase.",
            "|posizione a fine fase − posizione a inizio fase|", "Controlla che il movimento sia completo e sempre uguale.",
            "0", true, false, f => f.AmpiezzaMm);
        Fase("durata", "Durata", "s", GruppoMetrica.Ripetizione, "quanto dura la fase.", "fine della fase − inizio della fase",
            "In discesa una durata più lunga indica un movimento più controllato.", "0.00", true, true, f => f.DurataS);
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
        Relativa("forza_media_kg", "Forza media relativa", "N/kg", "Forza media della fase", d => d.ForzaMediaN);
        Relativa("forza_max_kg", "Forza massima relativa", "N/kg", "Forza massima", d => d.ForzaMaxN);
        Relativa("potenza_media_kg", "Potenza media relativa", "W/kg", "Potenza media della fase", d => d.PotenzaMediaW);
        Relativa("potenza_max_kg", "Potenza massima relativa", "W/kg", "Potenza massima", d => d.PotenzaMaxW);
        Relativa("lavoro_kg", "Lavoro relativo", "J/kg", "Lavoro", d => d.LavoroJ);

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
        return l;
    }
}
