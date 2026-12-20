using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Reports;

/// <summary>Una misura di ripetizione mostrata in Allenamento. Valore è NaN se la fase manca.</summary>
public sealed record MisuraAllenamento(string Id, string Nome, string Unita, string Formato, bool Eccentrica,
    Func<Ripetizione, double> Valore)
{
    public string Intestazione => $"{Nome} ({Unita})";

    /// <summary>Nome più corto per il display, dove lo spazio è poco.</summary>
    public string? NomeDisplay { get; init; }
}

/// <summary>Misure del display e del grafico delle ripetizioni di Allenamento, oltre alla velocità principale della serie.</summary>
public static class MisureAllenamento
{
    private static readonly MisuraAllenamento Mpv =
        new("mpv", "Velocità media di spinta, MPV", "m/s", "0.00", false, r => r.Propulsiva.MpvMs);

    private static readonly IReadOnlyList<MisuraAllenamento> Tutte =
    [
        new("v_picco", "Velocità max", "m/s", "0.00", false, r => r.Concentrica.VelocitaPiccoMs),
        new("tempo_picco_v", "Tempo velocità max", "s", "0.00", false, r => r.Concentrica.TempoAlPiccoS),
        new("spazio_picco_v", "Spazio velocità max", "mm", "0", false, r => r.Concentrica.PosizionePiccoMm),
        new("ampiezza", "Spostamento concentrico", "mm", "0", false, r => r.Concentrica.AmpiezzaMm),
        new("oltre_iniziale", "Concentrico oltre la pos. iniziale", "mm", "0", false, r => r.ConcentricoOltreInizialeMm),
        new("da_iniziale_ecc", "Eccentrico dalla pos. iniziale", "mm", "0", true, r => r.EccentricoDaInizialeMm)
            { NomeDisplay = "Ecc. da pos. iniziale (mm)" },
        new("ampiezza_ecc", "Spostamento eccentrico totale", "mm", "0", true, r => r.Eccentrica?.AmpiezzaMm ?? double.NaN)
            { NomeDisplay = "Eccentrico totale (mm)" },
        new("parziale_ecc", "Spostamento eccentrico parziale", "mm", "0", true, r => r.EccentricoParzialeMm),
        new("durata", "Durata concentrica", "s", "0.00", false, r => r.Concentrica.DurataS),
        new("durata_ecc", "Durata eccentrica", "s", "0.00", true, r => r.Eccentrica?.DurataS ?? double.NaN),
    ];

    /// <summary>
    /// Valori dell'ultima ripetizione accanto alla velocità principale. L'ultimo è la profondità dalla posizione iniziale,
    /// oppure la discesa totale negli esercizi che iniziano in salita, dove la posizione iniziale è il punto più basso.
    /// </summary>
    public static IReadOnlyList<MisuraAllenamento> Display(bool iniziaConEccentrica) =>
        Tutte.Where(m => m.Id is "v_picco" or "tempo_picco_v" or "spazio_picco_v"
            || m.Id == (iniziaConEccentrica ? "da_iniziale_ecc" : "ampiezza_ecc")).ToList();

    /// <summary>Misure da scegliere; la MPV solo se non è già la velocità principale, che nel grafico è la prima voce.</summary>
    public static IReadOnlyList<MisuraAllenamento> DelGrafico(MetricaPrincipale metrica) =>
        metrica == MetricaPrincipale.Mpv ? Tutte : [Mpv, .. Tutte];
}
