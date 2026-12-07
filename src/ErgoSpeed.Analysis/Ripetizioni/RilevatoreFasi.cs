using ErgoSpeed.Analysis.Segnale;

namespace ErgoSpeed.Analysis.Ripetizioni;

public static class RilevatoreFasi
{
    /// <summary>
    /// Divide il segnale in fasi di movimento nello stesso verso con |v| ≥ soglia, unendo le pause
    /// più brevi di FermoFineFaseS. Tiene solo le fasi con ampiezza e durata minime.
    /// Con soloChiuse esclude le fasi che finiscono a meno di FermoFineFaseS dalla fine del segnale.
    /// </summary>
    public static IReadOnlyList<Fase> Trova(SegnaleFiltrato s, ParametriRilevamento p, bool soloChiuse = false)
    {
        var v = s.VelocitaMs;
        int n = v.Length;
        int bucoMassimo = (int)Math.Round(p.FermoFineFaseS * s.Fs);
        var fasi = new List<Fase>();

        int i = 0;
        while (i < n)
        {
            int segno = Segno(v[i], p.SogliaVelocitaMs);
            if (segno == 0) { i++; continue; }

            int inizio = i, j = i;
            while (true)
            {
                while (j < n && Segno(v[j], p.SogliaVelocitaMs) == segno) j++;
                int k = j;
                while (k < n && Segno(v[k], p.SogliaVelocitaMs) == 0) k++;
                if (k < n && Segno(v[k], p.SogliaVelocitaMs) == segno && k - j <= bucoMassimo) { j = k; continue; }
                break;
            }
            int fine = j - 1;
            i = j;

            if (soloChiuse && n - 1 - fine < bucoMassimo) continue;
            double ampiezzaMm = Math.Abs(s.PosizioneM[fine] - s.PosizioneM[inizio]) * 1000;
            double durataS = (fine - inizio) / s.Fs;
            if (ampiezzaMm < p.AmpiezzaMinimaMm || durataS < p.DurataMinimaS) continue;

            bool versoAlto = segno > 0;
            var verso = versoAlto == p.ConcentricaVersoAlto ? VersoFase.Concentrica : VersoFase.Eccentrica;
            fasi.Add(new Fase(verso, inizio, fine));
        }
        return fasi;
    }

    private static int Segno(double v, double soglia) => v >= soglia ? 1 : v <= -soglia ? -1 : 0;
}
