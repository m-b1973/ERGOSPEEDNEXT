namespace ErgoSpeed.Analysis.Profili;

public readonly record struct RisultatoRegressione(double Intercetta, double Pendenza, double R2);

public static class Regressione
{
    /// <summary>Minimi quadrati y = intercetta + pendenza·x.</summary>
    public static RisultatoRegressione Lineare(IReadOnlyList<double> x, IReadOnlyList<double> y)
    {
        if (x.Count != y.Count || x.Count < 2)
            throw new ArgumentException("Servono almeno 2 punti con x e y della stessa lunghezza.");
        double mx = x.Average(), my = y.Average(), sxx = 0, sxy = 0;
        for (int i = 0; i < x.Count; i++)
        {
            sxx += (x[i] - mx) * (x[i] - mx);
            sxy += (x[i] - mx) * (y[i] - my);
        }
        if (sxx == 0) throw new ArgumentException("I valori di x sono tutti uguali: retta non calcolabile.");

        double pendenza = sxy / sxx, intercetta = my - pendenza * mx, ssRes = 0, ssTot = 0;
        for (int i = 0; i < x.Count; i++)
        {
            double previsto = intercetta + pendenza * x[i];
            ssRes += (y[i] - previsto) * (y[i] - previsto);
            ssTot += (y[i] - my) * (y[i] - my);
        }
        return new RisultatoRegressione(intercetta, pendenza, ssTot == 0 ? 1 : 1 - ssRes / ssTot);
    }
}
