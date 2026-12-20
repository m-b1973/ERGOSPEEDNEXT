namespace ErgoSpeed.Analysis.Metriche;

/// <summary>
/// Grafico della Guida (PNG incorporato in Metriche/Immagini) e metriche che spiega. La prima decide in quale gruppo della
/// Guida compare.
/// </summary>
public sealed record FiguraGuida(string Nome, string Titolo, IReadOnlyList<string> Ids)
{
    private readonly Lazy<byte[]> _png = new(() =>
    {
        using var risorsa = typeof(FiguraGuida).Assembly.GetManifestResourceStream($"Guida.{Nome}.png")
            ?? throw new InvalidOperationException($"Grafico della Guida «{Nome}» mancante.");
        using var memoria = new MemoryStream();
        risorsa.CopyTo(memoria);
        return memoria.ToArray();
    });

    public byte[] Png => _png.Value;
}

/// <summary>Grafici della Guida: ripetizioni vere, con le fasi colorate e il calcolo scritto con i numeri.</summary>
public static class FigureGuida
{
    public static IReadOnlyList<FiguraGuida> Tutte { get; } =
    [
        new("segnale", "Dal filo ai numeri, e le fasi", ["base_segnale", "base_fasi"]),
        new("salita_lenta", "Fase propulsiva in una salita lenta", ["base_propulsiva"]),
        new("velocita", "Velocità massima (V picco)", ["v_picco", "tempo_picco_v", "spazio_picco_v"]),
        new("discesa", "La discesa controllata",
            ["v_media_ecc", "v_picco_ecc", "tempo_picco_v_ecc", "spazio_picco_v_ecc", "acc_max_ecc", "tempo_acc_max_ecc", "spazio_acc_max_ecc"]),
        new("forza", "Forza massima e RFD", ["forza_max", "tempo_forza_max", "spazio_forza_max", "rfd", "forza_max_kg", "base_massa"]),
        new("frenata", "Forza, potenza e RFD di frenata",
            ["forza_max_ecc", "tempo_forza_max_ecc", "spazio_forza_max_ecc", "rfd_ecc", "potenza_max_ecc", "tempo_potenza_max_ecc", "spazio_potenza_max_ecc"]),
        new("potenza", "Potenza", ["potenza_max", "tempo_potenza_max", "spazio_potenza_max", "potenza_media_spinta", "potenza_max_kg"]),
        new("mpv", "MPV: velocità media propulsiva", ["mpv", "percentuale_propulsiva", "v_media"]),
        new("spostamenti", "Spostamenti e durate",
            ["ampiezza", "da_iniziale_ecc", "ampiezza_ecc", "parziale_ecc", "oltre_iniziale", "durata", "durata_ecc", "rapporto_ecc_conc", "pausa", "tempo_sotto_tensione"]),
        new("perdita", "Perdita di velocità", ["perdita"]),
    ];

    /// <summary>
    /// I grafici delle metriche date, ognuno una volta sola: nel gruppo della sua prima metrica, oppure, se la ricerca l'ha
    /// esclusa, in quello della prima metrica trovata.
    /// </summary>
    public static ILookup<GruppoMetrica, FiguraGuida> PerGruppo(IEnumerable<DefinizioneMetrica> metriche)
    {
        var gruppi = metriche.ToDictionary(m => m.Id, m => m.Gruppo);
        return Tutte.Where(f => f.Ids.Any(gruppi.ContainsKey)).ToLookup(f => gruppi[f.Ids.First(gruppi.ContainsKey)]);
    }

    /// <summary>Esempio della metrica seguito dal nome del grafico in cui si vede; vuoto se non c'è.</summary>
    internal static string Esempio(string id) =>
        EsempiGuida.Testi.TryGetValue(id, out var testo)
            ? $"{testo} Grafico «{Tutte.First(f => f.Ids.Contains(id)).Titolo}»."
            : "";
}
