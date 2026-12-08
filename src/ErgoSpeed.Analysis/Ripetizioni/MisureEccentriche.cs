namespace ErgoSpeed.Analysis.Ripetizioni;

/// <summary>Misure ricavate dalla fase eccentrica (§8, aggiunta dell'8 dicembre 2026).</summary>
public static class MisureEccentriche
{
    /// <summary>Durata eccentrica divisa per la durata concentrica; NaN senza eccentrica o con concentrica di durata nulla.</summary>
    public static double RapportoTempi(Ripetizione r) =>
        r.Eccentrica is { } e && r.Concentrica.DurataS > 0 ? e.DurataS / r.Concentrica.DurataS : double.NaN;

    /// <summary>Media delle velocità medie eccentriche disponibili; NaN se nessuna ripetizione ha l'eccentrica.</summary>
    public static double VelocitaMedia(IEnumerable<Ripetizione> ripetizioni)
    {
        var valori = ripetizioni.Select(r => r.Eccentrica?.VelocitaMediaMs ?? double.NaN).Where(double.IsFinite).ToList();
        return valori.Count > 0 ? valori.Average() : double.NaN;
    }
}
