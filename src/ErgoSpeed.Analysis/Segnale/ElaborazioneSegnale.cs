namespace ErgoSpeed.Analysis.Segnale;

public static class ElaborazioneSegnale
{
    public const double FrequenzaCampionamento = 1000.0;
    public const double FrequenzaTaglio = 10.0;

    public static SegnaleFiltrato Elabora(IReadOnlyList<Campione> campioni,
        double fs = FrequenzaCampionamento, double taglioHz = FrequenzaTaglio)
    {
        if (campioni.Count < 2) return SegnaleFiltrato.Vuoto;
        var posizione = Ricampiona(campioni, fs);
        if (posizione.Length < 3) return SegnaleFiltrato.Vuoto;

        var filtrata = FiltroButterworth.FiltraFaseZero(posizione, fs, taglioHz);
        var velocita = Derivata(filtrata, fs);
        var accelerazione = Derivata(velocita, fs);
        return new SegnaleFiltrato(campioni[0].TempoS, fs, filtrata, velocita, accelerazione);
    }

    /// <summary>Interpolazione lineare a passo 1/fs da t0 a tN compresi; risultato in metri.</summary>
    public static double[] Ricampiona(IReadOnlyList<Campione> campioni, double fs)
    {
        double t0 = campioni[0].TempoS, tN = campioni[^1].TempoS;
        int n = (int)Math.Floor((tN - t0) * fs + 1e-9) + 1;
        var y = new double[n];
        int j = 0;
        for (int i = 0; i < n; i++)
        {
            double t = t0 + i / fs;
            while (j < campioni.Count - 2 && campioni[j + 1].TempoS < t) j++;
            var a = campioni[j];
            var b = campioni[Math.Min(j + 1, campioni.Count - 1)];
            double u = b.TempoS > a.TempoS ? Math.Clamp((t - a.TempoS) / (b.TempoS - a.TempoS), 0, 1) : 0;
            y[i] = (a.PosizioneMm + (b.PosizioneMm - a.PosizioneMm) * u) / 1000.0;
        }
        return y;
    }

    /// <summary>Differenze centrali all'interno, differenze unilaterali agli estremi.</summary>
    public static double[] Derivata(double[] x, double fs)
    {
        int n = x.Length;
        var d = new double[n];
        if (n < 2) return d;
        d[0] = (x[1] - x[0]) * fs;
        d[n - 1] = (x[n - 1] - x[n - 2]) * fs;
        for (int i = 1; i < n - 1; i++) d[i] = (x[i + 1] - x[i - 1]) * fs / 2;
        return d;
    }
}
