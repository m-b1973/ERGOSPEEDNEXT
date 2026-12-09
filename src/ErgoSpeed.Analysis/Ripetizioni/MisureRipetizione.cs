namespace ErgoSpeed.Analysis.Ripetizioni;

/// <summary>Misure della ripetizione intera (§8, metriche estese).</summary>
public static class MisureRipetizione
{
    /// <summary>Inizio della salita − fine della discesa, solo se la discesa viene prima; altrimenti NaN.</summary>
    public static double Pausa(Ripetizione r) =>
        r.Eccentrica is { } e && e.InizioS < r.Concentrica.InizioS
            ? Math.Max(0, r.Concentrica.InizioS - (e.InizioS + e.DurataS))
            : double.NaN;

    /// <summary>Discesa + pausa + salita; senza discesa solo la salita.</summary>
    public static double TempoSottoTensione(Ripetizione r)
    {
        // importate da riepilogo: senza gli istanti delle fasi non si sa quanto durino insieme
        if (r.Eccentrica is { } e && !(double.IsFinite(e.InizioS) && double.IsFinite(r.Concentrica.InizioS)))
            return double.NaN;
        double pausa = Pausa(r);
        return r.Concentrica.DurataS + (r.Eccentrica?.DurataS ?? 0) + (double.IsFinite(pausa) ? pausa : 0);
    }
}
