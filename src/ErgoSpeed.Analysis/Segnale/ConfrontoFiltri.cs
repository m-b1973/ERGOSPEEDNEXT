using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Analysis.Segnale;

/// <summary>Modi di ricavare la velocità dai campioni. Le misure salvate usano sempre Hz10: gli altri due servono per confronto.</summary>
public enum TipoFiltro { Hz10, Media5mm, Grezzo }

/// <summary>Velocità nel tempo; i passi sono regolari solo con Hz10.</summary>
public sealed record CurvaVelocita(double[] TempiS, double[] VelocitaMs);

/// <summary>Il picco della salita con un filtro: velocità e tempo dall'inversione, come in Ripetizione.TempoAlPiccoS.</summary>
public readonly record struct PiccoSalita(double VelocitaMs, double TempoS)
{
    public static PiccoSalita Mancante { get; } = new(double.NaN, double.NaN);
}

public static class ConfrontoFiltri
{
    /// <summary>
    /// Senza filtro la velocità è lo spazio ÷ tempo tra un campione e il successivo (1 mm); con la media su 5 mm tra un campione
    /// e il quinto dopo. Il valore sta a metà dell'intervallo, quindi il picco non viene ritardato. Da fermo il sensore ripete
    /// l'ultima posizione: lì i cinque campioni coprono meno di 5 mm.
    /// </summary>
    public static CurvaVelocita Velocita(IReadOnlyList<Campione> campioni, TipoFiltro filtro)
    {
        if (filtro == TipoFiltro.Hz10)
        {
            var s = ElaborazioneSegnale.Elabora(campioni);
            return new CurvaVelocita(Enumerable.Range(0, s.Lunghezza).Select(s.Tempo).ToArray(), s.VelocitaMs);
        }
        int passo = filtro == TipoFiltro.Grezzo ? 1 : 5;
        var tempi = new List<double>(campioni.Count);
        var velocita = new List<double>(campioni.Count);
        for (int i = passo; i < campioni.Count; i++)
        {
            Campione a = campioni[i - passo], b = campioni[i];
            double dt = b.TempoS - a.TempoS;
            if (dt <= 0) continue;
            tempi.Add((a.TempoS + b.TempoS) / 2);
            velocita.Add((b.PosizioneMm - a.PosizioneMm) / 1000 / dt);
        }
        return new CurvaVelocita([.. tempi], [.. velocita]);
    }

    /// <summary>
    /// Picco di ogni salita con la curva data. L'inizio e la fine della salita restano quelli delle misure salvate, così la
    /// differenza dipende solo dal filtro.
    /// </summary>
    public static IReadOnlyList<PiccoSalita> Picchi(CurvaVelocita curva, IReadOnlyList<Ripetizione> ripetizioni) =>
        ripetizioni.Select(r =>
        {
            double inizio = r.Concentrica.InizioS, fine = inizio + r.Concentrica.DurataS;
            if (!double.IsFinite(inizio) || !double.IsFinite(fine)) return PiccoSalita.Mancante;
            int primo = Array.BinarySearch(curva.TempiS, inizio);
            if (primo < 0) primo = ~primo;
            double somma = 0, massimo = double.MinValue, minimo = double.MaxValue, tMassimo = 0, tMinimo = 0;
            int n = 0;
            for (int i = primo; i < curva.TempiS.Length && curva.TempiS[i] <= fine; i++, n++)
            {
                double v = curva.VelocitaMs[i];
                somma += v;
                if (v > massimo) (massimo, tMassimo) = (v, curva.TempiS[i]);
                if (v < minimo) (minimo, tMinimo) = (v, curva.TempiS[i]);
            }
            if (n == 0) return PiccoSalita.Mancante;
            // negli esercizi in cui la salita fa rientrare il filo la velocità del filo è negativa
            var (v0, t0) = somma >= 0 ? (massimo, tMassimo) : (-minimo, tMinimo);
            return new PiccoSalita(v0, t0 - inizio + r.AnticipoInversioneS);
        }).ToList();
}
