using ErgoSpeed.Analysis.Metriche;

namespace ErgoSpeed.Reports;

/// <summary>Colonne scelte per la tabella di Allenamento, salvate come elenco di Id.</summary>
public static class ColonneAllenamento
{
    public const string Chiave = "Allenamento.Colonne";
    private const string Nessuna = "nessuna";

    /// <summary>Metriche da scegliere. "mpv" vale per la velocità principale della serie, MPV o V media che sia.</summary>
    public static IReadOnlyList<DefinizioneMetrica> Scelte { get; } =
        CatalogoMetriche.DiRipetizione.Where(m => m.Id != "v_media")
            .OrderBy(m => Posizione(m.Id)).ToList();

    public static IReadOnlySet<string> Predefinite { get; } =
        CatalogoMetriche.PredefiniteAllenamento.Where(id => id != "v_media").ToHashSet();

    /// <summary>Le predefinite nel loro ordine, poi le altre nell'ordine dell'elenco unico.</summary>
    private static int Posizione(string id)
    {
        int i = CatalogoMetriche.PredefiniteAllenamento.ToList().IndexOf(id);
        return i < 0 ? int.MaxValue : i;
    }

    public static string Nome(DefinizioneMetrica m) => m.Id == "mpv" ? "Velocità principale: MPV o V media (m/s)" : m.Intestazione;

    public static bool Visibile(DefinizioneMetrica m, IReadOnlySet<string> scelte) =>
        scelte.Contains(m.Id == "v_media" ? "mpv" : m.Id);

    public static IReadOnlySet<string> Leggi(string? testo)
    {
        if (testo == Nessuna) return new HashSet<string>();
        var validi = Scelte.Select(m => m.Id).ToHashSet();
        var letti = (testo ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).Where(validi.Contains).ToHashSet();
        return letti.Count == 0 ? Predefinite : letti;
    }

    public static string Scrivi(IEnumerable<string> id)
    {
        var elenco = id.Distinct().ToList();
        return elenco.Count == 0 ? Nessuna : string.Join(';', elenco);
    }
}
