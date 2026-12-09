namespace ErgoSpeed.Analysis.Ripetizioni;

/// <summary>Intervallo di tempo occupato da una ripetizione, per evidenziarla sui grafici.</summary>
public static class IntervalloRipetizione
{
    /// <summary>Dall'inizio della prima fase (discesa o salita) alla fine dell'ultima, in secondi della serie.</summary>
    public static (double Inizio, double Fine) Di(Ripetizione r)
    {
        double inizio = r.Concentrica.InizioS, fine = r.Concentrica.InizioS + r.Concentrica.DurataS;
        if (r.Eccentrica is { } e)
        {
            inizio = Math.Min(inizio, e.InizioS);
            fine = Math.Max(fine, e.InizioS + e.DurataS);
        }
        return (inizio, fine);
    }

    /// <summary>Indice della ripetizione che contiene l'istante, altrimenti della più vicina; null se non ce ne sono.</summary>
    public static int? AlTempo(IReadOnlyList<Ripetizione> ripetizioni, double tempoS)
    {
        if (!double.IsFinite(tempoS)) return null;
        int? migliore = null;
        double distanzaMinima = double.MaxValue;
        for (int i = 0; i < ripetizioni.Count; i++)
        {
            var (inizio, fine) = Di(ripetizioni[i]);
            double distanza = tempoS < inizio ? inizio - tempoS : tempoS > fine ? tempoS - fine : 0;
            if (distanza < distanzaMinima)
            {
                distanzaMinima = distanza;
                migliore = i;
            }
        }
        return migliore;
    }
}
