namespace ErgoSpeed.Analysis.Segnale;

/// <summary>Passa-basso Butterworth del 4° ordine (due sezioni del secondo ordine), applicato in avanti e all'indietro.</summary>
public static class FiltroButterworth
{
    private static readonly double[] FattoriQ =
        [1 / (2 * Math.Cos(Math.PI / 8)), 1 / (2 * Math.Cos(3 * Math.PI / 8))];

    public static double[] FiltraFaseZero(double[] x, double fs, double taglioHz)
    {
        int n = x.Length;
        if (n < 2) return (double[])x.Clone();

        // Estensione dispari ai due lati per ridurre gli effetti di bordo.
        int pad = Math.Min(n - 1, (int)(3 * fs / taglioHz));
        var esteso = new double[n + 2 * pad];
        for (int i = 0; i < pad; i++) esteso[i] = 2 * x[0] - x[pad - i];
        Array.Copy(x, 0, esteso, pad, n);
        for (int i = 0; i < pad; i++) esteso[pad + n + i] = 2 * x[n - 1] - x[n - 2 - i];

        var sezioni = FattoriQ.Select(q => Biquad.PassaBasso(fs, taglioHz, q)).ToArray();
        foreach (var s in sezioni) s.Filtra(esteso);
        Array.Reverse(esteso);
        foreach (var s in sezioni) s.Filtra(esteso);
        Array.Reverse(esteso);

        var y = new double[n];
        Array.Copy(esteso, pad, y, 0, n);
        return y;
    }

    private readonly record struct Biquad(double B0, double B1, double B2, double A1, double A2)
    {
        public static Biquad PassaBasso(double fs, double fc, double q)
        {
            double w0 = 2 * Math.PI * fc / fs, cos = Math.Cos(w0), alfa = Math.Sin(w0) / (2 * q), a0 = 1 + alfa;
            return new Biquad((1 - cos) / 2 / a0, (1 - cos) / a0, (1 - cos) / 2 / a0, -2 * cos / a0, (1 - alfa) / a0);
        }

        /// <summary>Forma diretta II trasposta, sul posto; stato iniziale a regime sul primo valore.</summary>
        public void Filtra(double[] x)
        {
            if (x.Length == 0) return;
            double z2 = (B2 - A2) * x[0];
            double z1 = (B1 - A1) * x[0] + z2;
            for (int i = 0; i < x.Length; i++)
            {
                double xi = x[i];
                double y = B0 * xi + z1;
                z1 = B1 * xi - A1 * y + z2;
                z2 = B2 * xi - A2 * y;
                x[i] = y;
            }
        }
    }
}
