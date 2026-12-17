using ErgoSpeed.Analysis.Metriche;

namespace ErgoSpeed.Reports;

/// <summary>Gruppi di colonne visibili nella tabella delle ripetizioni dello Storico, salvati come testo.</summary>
public static class GruppiColonne
{
    public const string Chiave = "Storico.GruppiVisibili";
    private const string Nessuno = "nessuno";

    public static IReadOnlyList<GruppoMetrica> Tutti { get; } =
        Enum.GetValues<GruppoMetrica>().Where(g => g is not (GruppoMetrica.Basi or GruppoMetrica.Profili)).ToList();

    public static IReadOnlySet<GruppoMetrica> Predefiniti { get; } =
        new HashSet<GruppoMetrica> { GruppoMetrica.Velocita, GruppoMetrica.Spinta, GruppoMetrica.Ripetizione, GruppoMetrica.Stime };

    public static IReadOnlySet<GruppoMetrica> Leggi(string? testo)
    {
        if (testo == Nessuno) return new HashSet<GruppoMetrica>();
        var letti = (testo ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => Enum.TryParse<GruppoMetrica>(p, out var g) && Tutti.Contains(g) ? g : (GruppoMetrica?)null)
            .OfType<GruppoMetrica>().ToHashSet();
        return letti.Count == 0 ? Predefiniti : letti;
    }

    public static string Scrivi(IEnumerable<GruppoMetrica> gruppi)
    {
        var elenco = gruppi.Distinct().Select(g => g.ToString()).ToList();
        return elenco.Count == 0 ? Nessuno : string.Join(';', elenco);
    }
}
