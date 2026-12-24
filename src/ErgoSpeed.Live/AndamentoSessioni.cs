using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;

namespace ErgoSpeed.Live;

/// <summary>Una misura da seguire nel tempo: un solo valore per sessione e carico, dalle ripetizioni non escluse.</summary>
public sealed record MisuraAndamento(string Id, string Nome, string Formato, Func<IReadOnlyList<Ripetizione>, double> Valore);

/// <summary>Una sessione con le ripetizioni valide di un esercizio, per carico.</summary>
public sealed record SessioneAndamento(RiepilogoSessione Sessione, IReadOnlyDictionary<double, IReadOnlyList<Ripetizione>> PerCarico);

/// <summary>Variazione tra la prima e l'ultima sessione che hanno quel carico.</summary>
public readonly record struct Variazione(double Prima, double Ultima)
{
    public double Differenza => Ultima - Prima;

    /// <summary>Frazione rispetto alla prima (0,05 = 5%).</summary>
    public double Frazione => Prima > 0 ? Differenza / Prima : double.NaN;
}

/// <summary>Sessioni dalla più vecchia alla più recente, carichi dal più leggero.</summary>
public sealed record Andamento(MisuraAndamento Misura, IReadOnlyList<SessioneAndamento> Sessioni, IReadOnlyList<double> Carichi)
{
    /// <summary>NaN se la sessione non ha quel carico o la misura manca.</summary>
    public double Valore(int sessione, double carico) =>
        Sessioni[sessione].PerCarico.TryGetValue(carico, out var r) ? Misura.Valore(r) : double.NaN;

    /// <summary>Profondità media (eccentrico dalla posizione iniziale) della sessione a quel carico; NaN se manca.</summary>
    public double Profondita(int sessione, double carico) =>
        Sessioni[sessione].PerCarico.TryGetValue(carico, out var r)
            ? r.Select(x => x.EccentricoDaInizialeMm).Where(double.IsFinite).DefaultIfEmpty(double.NaN).Average()
            : double.NaN;

    /// <summary>
    /// Per ogni carico, le sessioni la cui profondità media si scosta dalla mediana delle sessioni con quel carico più della
    /// tolleranza: lì il confronto non è a parità di movimento.
    /// </summary>
    public IReadOnlyList<(double CaricoKg, int Sessione, double ProfonditaMm, double MedianaMm)> ProfonditaFuori(double tolleranzaMm)
    {
        var elenco = new List<(double, int, double, double)>();
        foreach (double carico in Carichi)
        {
            var medie = Enumerable.Range(0, Sessioni.Count).Select(i => Profondita(i, carico)).ToList();
            double mediana = ControlloProfondita.Mediana(medie);
            foreach (int i in ControlloProfondita.FuoriTolleranza(medie, tolleranzaMm)) elenco.Add((carico, i, medie[i], mediana));
        }
        return elenco;
    }

    /// <summary>null se meno di due sessioni hanno un valore per quel carico.</summary>
    public Variazione? Variazione(double carico)
    {
        var valori = Enumerable.Range(0, Sessioni.Count).Select(i => Valore(i, carico)).Where(double.IsFinite).ToList();
        return valori.Count < 2 ? null : new Variazione(valori[0], valori[^1]);
    }
}

/// <summary>Confronto tra due o più sessioni dello stesso atleta, per esercizio e carico (§13.4).</summary>
public sealed class AndamentoSessioni(Archivio archivio)
{
    private readonly Dictionary<(long Sessione, long Esercizio), SessioneAndamento> _lette = [];

    public static IReadOnlyList<MisuraAndamento> Misure(MetricaPrincipale metrica) =>
    [
        new("velocita", (metrica == MetricaPrincipale.Mpv ? "Velocità media di spinta, MPV" : "Velocità media concentrica") +
            " (m/s), migliore", "0.00", Massimo(r => r.Valore(metrica))),
        new("picco", "V picco concentrica (m/s), migliore", "0.00", Massimo(r => r.Concentrica.VelocitaPiccoMs)),
        new("potenza", "Potenza media di spinta (W), migliore", "0", Massimo(r => r.Propulsiva.PotenzaMediaW)),
        new("ampiezza", "Spostamento concentrico (mm), media", "0", Media(r => r.Concentrica.AmpiezzaMm)),
        new("oltre_iniziale", "Concentrico oltre la posizione iniziale (mm), massimo", "0", Massimo(r => r.ConcentricoOltreInizialeMm)),
        new("da_iniziale_ecc", "Eccentrico dalla posizione iniziale (mm), media", "0", Media(r => r.EccentricoDaInizialeMm)),
        new("ampiezza_ecc", "Spostamento eccentrico totale (mm), media", "0", Media(r => r.Eccentrica?.AmpiezzaMm)),
        new("v_media_ecc", "V media eccentrica (m/s), media", "0.00", Media(r => r.Eccentrica?.VelocitaMediaMs)),
        new("durata", "Durata concentrica (s), media", "0.00", Media(r => r.Concentrica.DurataS)),
        new("durata_ecc", "Durata eccentrica (s), media", "0.00", Media(r => r.Eccentrica?.DurataS)),
        new("ripetizioni", "Numero di ripetizioni", "0", r => r.Count),
    ];

    /// <summary>Le sessioni senza ripetizioni valide dell'esercizio restano, con valori vuoti.</summary>
    public Andamento Calcola(IEnumerable<long> sessioni, long esercizioId, MisuraAndamento misura)
    {
        var lette = sessioni.Distinct().Select(id => Leggi(id, esercizioId)).OrderBy(s => s.Sessione.DataOra).ThenBy(s => s.Sessione.Id).ToList();
        if (lette.Select(s => s.Sessione.AtletaId).Distinct().Count() > 1)
            throw new ArgumentException("Si possono confrontare solo sessioni dello stesso atleta.");
        return new Andamento(misura, lette, lette.SelectMany(s => s.PerCarico.Keys).Distinct().Order().ToList());
    }

    /// <summary>Le serie già lette restano in memoria: cambiare misura o togliere una sessione è immediato.</summary>
    private SessioneAndamento Leggi(long sessione, long esercizioId)
    {
        if (_lette.TryGetValue((sessione, esercizioId), out var gia)) return gia;
        var perCarico = new Dictionary<double, List<Ripetizione>>();
        foreach (var riepilogo in archivio.SerieDellaSessione(sessione).Where(s => s.EsercizioId == esercizioId))
        {
            var valide = archivio.LeggiSerie(riepilogo.Id, conCampioni: false).Ripetizioni.Where(r => !r.Esclusa).Select(r => r.Misure).ToList();
            if (valide.Count == 0) continue;
            double carico = Math.Round(riepilogo.CaricoKg, 2);
            if (!perCarico.TryGetValue(carico, out var elenco)) perCarico[carico] = elenco = [];
            elenco.AddRange(valide);
        }
        return _lette[(sessione, esercizioId)] = new SessioneAndamento(archivio.LeggiSessione(sessione),
            perCarico.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<Ripetizione>)kv.Value));
    }

    private static Func<IReadOnlyList<Ripetizione>, double> Massimo(Func<Ripetizione, double?> valore) =>
        r => Finiti(r, valore) is { Count: > 0 } v ? v.Max() : double.NaN;

    private static Func<IReadOnlyList<Ripetizione>, double> Media(Func<Ripetizione, double?> valore) =>
        r => Finiti(r, valore) is { Count: > 0 } v ? v.Average() : double.NaN;

    private static List<double> Finiti(IReadOnlyList<Ripetizione> ripetizioni, Func<Ripetizione, double?> valore) =>
        ripetizioni.Select(r => valore(r) ?? double.NaN).Where(double.IsFinite).ToList();
}
