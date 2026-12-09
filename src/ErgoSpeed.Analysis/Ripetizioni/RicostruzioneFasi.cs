using ErgoSpeed.Analysis.Segnale;

namespace ErgoSpeed.Analysis.Ripetizioni;

/// <summary>Ricalcolo delle misure da accelerazione per le serie salvate prima del piano 8 (fasi da inizio e durata).</summary>
public static class RicostruzioneFasi
{
    public static IReadOnlyList<(MisureDinamiche? Salita, MisureDinamiche? Discesa)> Dinamiche(
        IReadOnlyList<Campione> campioni, IReadOnlyList<Ripetizione> ripetizioni, bool concentricaVersoAlto, double massaSistemaKg)
    {
        if (campioni.Count < 2) return ripetizioni.Select(_ => ((MisureDinamiche?)null, (MisureDinamiche?)null)).ToList();
        var segnale = ElaborazioneSegnale.Elabora(campioni);
        var p = new ParametriRilevamento { ConcentricaVersoAlto = concentricaVersoAlto };

        MisureDinamiche? Misura(MisureFase? f)
        {
            if (f is null || !double.IsFinite(f.InizioS) || !double.IsFinite(f.DurataS)) return null;
            int inizio = (int)Math.Round((f.InizioS - segnale.T0) * segnale.Fs);
            int fine = inizio + (int)Math.Round(f.DurataS * segnale.Fs);
            if (inizio < 0 || fine >= segnale.Lunghezza || fine <= inizio) return null;
            return CalcoloDinamica.Misura(segnale, new Fase(f.Verso, inizio, fine), p, massaSistemaKg);
        }

        return ripetizioni.Select(r => (Misura(r.Concentrica), Misura(r.Eccentrica))).ToList();
    }
}
