using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Data;

/// <summary>Carico e ripetizioni di una serie dell'esercizio, come entrano nel profilo.</summary>
public sealed record SeriePerProfilo(double CaricoKg, IReadOnlyList<RipetizioneArchiviata> Ripetizioni);

/// <summary>Profondità delle ripetizioni valide di un carico: media, minima e massima (mm dalla posizione iniziale).</summary>
public sealed record ProfonditaCarico(double CaricoKg, double MediaMm, double MinMm, double MaxMm, int Ripetizioni);

/// <summary>
/// La profondità (eccentrico dalla posizione iniziale) decide se due misure dello stesso atleta si possono confrontare: la
/// forza dipende dall'angolo al ginocchio. Un gruppo (un carico del profilo, una sessione del confronto) è fuori tolleranza
/// se la sua profondità media si scosta più della tolleranza dalla mediana dei gruppi.
/// </summary>
public static class ControlloProfondita
{
    /// <summary>Profondità delle ripetizioni non escluse che ce l'hanno (NaN negli esercizi che iniziano in salita).</summary>
    public static List<double> Profondita(IEnumerable<RipetizioneArchiviata> ripetizioni) =>
        ripetizioni.Where(r => !r.Esclusa).Select(r => r.Misure.EccentricoDaInizialeMm).Where(double.IsFinite).ToList();

    /// <summary>Per carico, dal più leggero; con un filtro solo le ripetizioni dentro l'intervallo. I carichi senza profondità mancano.</summary>
    public static IReadOnlyList<ProfonditaCarico> PerCarico(IEnumerable<SeriePerProfilo> serie, IntervalloProfondita? filtro = null) =>
        serie.GroupBy(s => Math.Round(s.CaricoKg, 2))
            .Select(g => (Carico: g.Key, Mm: Profondita(g.SelectMany(s => s.Ripetizioni))
                .Where(mm => filtro is null || filtro.Contiene(mm)).ToList()))
            .Where(g => g.Mm.Count > 0)
            .OrderBy(g => g.Carico)
            .Select(g => new ProfonditaCarico(g.Carico, g.Mm.Average(), g.Mm.Min(), g.Mm.Max(), g.Mm.Count))
            .ToList();

    public static double Mediana(IEnumerable<double> valori)
    {
        var ordinati = valori.Where(double.IsFinite).Order().ToList();
        if (ordinati.Count == 0) return double.NaN;
        int m = ordinati.Count / 2;
        return ordinati.Count % 2 == 1 ? ordinati[m] : (ordinati[m - 1] + ordinati[m]) / 2;
    }

    /// <summary>Indici delle medie che si scostano dalla mediana più della tolleranza; con meno di due medie nessuno.</summary>
    public static IReadOnlyList<int> FuoriTolleranza(IReadOnlyList<double> medie, double tolleranzaMm)
    {
        if (medie.Count(double.IsFinite) < 2) return [];
        double mediana = Mediana(medie);
        return Enumerable.Range(0, medie.Count)
            .Where(i => double.IsFinite(medie[i]) && Math.Abs(medie[i] - mediana) > tolleranzaMm).ToList();
    }

    /// <summary>
    /// Intervallo proposto per il filtro del profilo: l'obiettivo di profondità dell'atleta ± tolleranza; senza obiettivo la
    /// mediana delle profondità della sessione ± tolleranza. null se non ci sono profondità.
    /// </summary>
    public static IntervalloProfondita? Proposto(double? obiettivoMm, IEnumerable<double> profondita, double tolleranzaMm)
    {
        double centro = obiettivoMm ?? Mediana(profondita);
        return double.IsFinite(centro)
            ? new IntervalloProfondita(Math.Round(centro - tolleranzaMm), Math.Round(centro + tolleranzaMm))
            : null;
    }
}
