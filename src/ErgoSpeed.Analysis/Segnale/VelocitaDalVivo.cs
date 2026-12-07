namespace ErgoSpeed.Analysis.Segnale;

/// <summary>Punto della traccia dal vivo: posizione in mm, velocità in m/s.</summary>
public readonly record struct PuntoTraccia(double TempoS, double PosizioneMm, double VelocitaMs);

/// <summary>
/// Velocità per la traccia mostrata durante la serie (specifica §6): differenza centrata su ±2 campioni, poi media
/// mobile sui 20 ms precedenti. Le misure delle ripetizioni non la usano: usano il segnale filtrato di
/// ElaborazioneSegnale.
/// </summary>
public static class VelocitaDalVivo
{
    public const int Semiampiezza = 2;
    public const double FinestraMediaS = 0.020;

    public static IReadOnlyList<PuntoTraccia> Calcola(IReadOnlyList<Campione> campioni)
    {
        int n = campioni.Count;
        var grezza = new double[n];
        for (int i = 0; i < n; i++)
        {
            int a = Math.Max(0, i - Semiampiezza), b = Math.Min(n - 1, i + Semiampiezza);
            double dt = campioni[b].TempoS - campioni[a].TempoS;
            grezza[i] = dt > 0 ? (campioni[b].PosizioneMm - campioni[a].PosizioneMm) / 1000 / dt : 0;
        }

        var punti = new PuntoTraccia[n];
        double somma = 0;
        int inizio = 0;
        for (int i = 0; i < n; i++)
        {
            somma += grezza[i];
            while (campioni[i].TempoS - campioni[inizio].TempoS > FinestraMediaS) somma -= grezza[inizio++];
            punti[i] = new PuntoTraccia(campioni[i].TempoS, campioni[i].PosizioneMm, somma / (i - inizio + 1));
        }
        return punti;
    }
}
