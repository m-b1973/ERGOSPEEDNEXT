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

    /// <summary>Attesa massima mostrata nei grafici dopo l'ultima ripetizione.</summary>
    public const double CodaMassimaS = 3;
    private const double MargineS = 0.5;

    /// <summary>
    /// Parte della serie da mostrare nei grafici: dalla prima all'ultima ripetizione con un piccolo margine. Senza i minuti
    /// di attesa all'inizio e alla fine, che schiaccerebbero le curve. ultimoMovimentoS allunga la fine al massimo di
    /// CodaMassimaS. null senza ripetizioni.
    /// </summary>
    public static (double Inizio, double Fine)? DellaSerie(IReadOnlyList<Ripetizione> ripetizioni, double? ultimoMovimentoS = null)
    {
        if (ripetizioni.Count == 0) return null;
        double inizio = Di(ripetizioni[0]).Inizio, fine = Di(ripetizioni[^1]).Fine;
        if (!double.IsFinite(inizio) || !double.IsFinite(fine)) return null;
        return (inizio - MargineS, Math.Clamp(ultimoMovimentoS ?? fine, fine, fine + CodaMassimaS) + MargineS);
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
