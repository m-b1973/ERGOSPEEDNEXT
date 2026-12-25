namespace ErgoSpeed.Analysis.Segnale;

/// <summary>Modi di ricavare la velocità dai campioni. Le misure salvate usano sempre Hz10: gli altri due servono per confronto.</summary>
public enum TipoFiltro { Hz10, Media5mm, Grezzo }

/// <summary>Velocità nel tempo; i passi sono regolari solo con Hz10.</summary>
public sealed record CurvaVelocita(double[] TempiS, double[] VelocitaMs);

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
    /// Il segnale come sarebbe con quel filtro, a passo regolare: posizione del sensore non filtrata, velocità della curva e
    /// accelerazione ricavata da quella velocità. Hz10 dà quello delle misure.
    /// </summary>
    public static SegnaleFiltrato Segnale(IReadOnlyList<Campione> campioni, TipoFiltro filtro)
    {
        const double fs = ElaborazioneSegnale.FrequenzaCampionamento;
        if (filtro == TipoFiltro.Hz10) return ElaborazioneSegnale.Elabora(campioni);
        var curva = Velocita(campioni, filtro);
        if (campioni.Count < 2 || curva.TempiS.Length < 2) return SegnaleFiltrato.Vuoto;
        var posizione = ElaborazioneSegnale.Ricampiona(campioni, fs);
        var velocita = new double[posizione.Length];
        int j = 0;
        for (int i = 0; i < velocita.Length; i++)
        {
            double t = campioni[0].TempoS + i / fs;
            while (j < curva.TempiS.Length - 2 && curva.TempiS[j + 1] < t) j++;
            double a = curva.TempiS[j], b = curva.TempiS[j + 1];
            double u = b > a ? Math.Clamp((t - a) / (b - a), 0, 1) : 0;
            velocita[i] = curva.VelocitaMs[j] + (curva.VelocitaMs[j + 1] - curva.VelocitaMs[j]) * u;
        }
        return new SegnaleFiltrato(campioni[0].TempoS, fs, posizione, velocita, ElaborazioneSegnale.Derivata(velocita, fs));
    }
}
