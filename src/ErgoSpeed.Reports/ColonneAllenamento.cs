using ErgoSpeed.Analysis.Metriche;

namespace ErgoSpeed.Reports;

/// <summary>Colonne scelte per la tabella di Allenamento, salvate come elenco di Id.</summary>
public static class ColonneAllenamento
{
    public const string Chiave = "Allenamento.Colonne";
    private const string Nessuna = "nessuna";

    /// <summary>
    /// Segna le scelte salvate dalla 1.0.18 in poi. Prima "mpv" valeva per la velocità principale della serie, MPV o V media
    /// che fosse: nelle scelte senza segno chi aveva "mpv" ritrova anche la V media, che ora è una colonna a sé.
    /// </summary>
    private const string Formato2 = "v2";

    /// <summary>Metriche da scegliere, prima le predefinite.</summary>
    public static IReadOnlyList<DefinizioneMetrica> Scelte { get; } =
        CatalogoMetriche.DiRipetizione.OrderBy(m => Posizione(m.Id)).ToList();

    public static IReadOnlySet<string> Predefinite { get; } = CatalogoMetriche.PredefiniteAllenamento.ToHashSet();

    /// <summary>Le predefinite nel loro ordine, poi le altre nell'ordine dell'elenco unico.</summary>
    private static int Posizione(string id)
    {
        int i = CatalogoMetriche.PredefiniteAllenamento.ToList().IndexOf(id);
        return i < 0 ? int.MaxValue : i;
    }

    public static bool Visibile(DefinizioneMetrica m, IReadOnlySet<string> scelte) => scelte.Contains(m.Id);

    public static IReadOnlySet<string> Leggi(string? testo)
    {
        if (testo == Nessuna) return new HashSet<string>();
        var validi = Scelte.Select(m => m.Id).ToHashSet();
        var voci = (testo ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries);
        var letti = voci.Where(validi.Contains).ToHashSet();
        if (!voci.Contains(Formato2) && letti.Contains("mpv")) letti.Add("v_media");
        return letti.Count == 0 ? Predefinite : letti;
    }

    public static string Scrivi(IEnumerable<string> id)
    {
        var elenco = id.Distinct().ToList();
        return elenco.Count == 0 ? Nessuna : string.Join(';', [.. elenco, Formato2]);
    }
}
