using ErgoSpeed.Analysis.Segnale;

namespace ErgoSpeed.Analysis.Ripetizioni;

public static class RilevatoreFasi
{
    /// <summary>
    /// Divide il segnale in fasi di movimento nello stesso verso con |v| ≥ soglia, unendo le pause
    /// più brevi di FermoFineFaseS. Tiene solo le fasi con ampiezza e durata minime.
    /// Con soloChiuse esclude le fasi che finiscono a meno di FermoFineFaseS dalla fine del segnale.
    /// Una breve sosta a metà discesa non la spezza: vedi SostaInDiscesa.
    /// </summary>
    public static IReadOnlyList<Fase> Trova(SegnaleFiltrato s, ParametriRilevamento p, bool soloChiuse = false)
    {
        var v = s.VelocitaMs;
        int n = v.Length;
        int bucoMassimo = (int)Math.Round(p.FermoFineFaseS * s.Fs);
        var tratti = new List<(int Segno, int Inizio, int Fine)>();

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

            if (tratti.Count > 0 && tratti[^1] is var prima && prima.Segno == segno && SostaInDiscesa(s, p, tratti, inizio))
                tratti[^1] = (segno, prima.Inizio, fine);
            else
                tratti.Add((segno, inizio, fine));
        }

        var fasi = new List<Fase>();
        foreach (var (segno, inizio, fine) in tratti)
        {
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

    /// <summary>
    /// true se tra i due tratti c'è una breve sosta a metà discesa. Non lo è l'assestamento dopo la salita (primo tratto
    /// sotto lo spostamento minimo) né, negli esercizi che iniziano in discesa, una sosta all'altezza di partenza: lì si è
    /// in piedi, per esempio dopo un salto, e la discesa vera comincia dopo.
    /// </summary>
    private static bool SostaInDiscesa(SegnaleFiltrato s, ParametriRilevamento p, List<(int Segno, int Inizio, int Fine)> tratti, int ripresa)
    {
        var prima = tratti[^1];
        bool discesa = prima.Segno > 0 != p.ConcentricaVersoAlto;
        if (!discesa || (ripresa - prima.Fine) / s.Fs > p.SostaDiscesaS) return false;
        double minimaM = p.AmpiezzaMinimaMm / 1000;
        if (Math.Abs(s.PosizioneM[prima.Fine] - s.PosizioneM[prima.Inizio]) < minimaM) return false;
        if (!p.IniziaConEccentrica) return true;
        // altezza di partenza: dove comincia la prima discesa vera (la serie può essere avviata prima di alzarsi)
        var discesaIniziale = tratti.First(t => t.Segno == prima.Segno && Math.Abs(s.PosizioneM[t.Fine] - s.PosizioneM[t.Inizio]) >= minimaM);
        return prima.Segno * (s.PosizioneM[prima.Fine] - s.PosizioneM[discesaIniziale.Inizio]) >= minimaM;
    }

    private static int Segno(double v, double soglia) => v >= soglia ? 1 : v <= -soglia ? -1 : 0;
}
