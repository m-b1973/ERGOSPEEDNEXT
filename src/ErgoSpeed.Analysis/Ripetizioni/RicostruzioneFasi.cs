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

    /// <summary>Salti salvati prima della 1.0.14: la salita si accorcia allo stacco. Le altre ripetizioni restano uguali.</summary>
    public static IReadOnlyList<Ripetizione> FinoAlloStacco(IReadOnlyList<Campione> campioni, IReadOnlyList<Ripetizione> ripetizioni,
        bool concentricaVersoAlto, double massaSistemaKg)
    {
        if (campioni.Count < 2) return ripetizioni;
        var segnale = ElaborazioneSegnale.Elabora(campioni);
        var p = new ParametriRilevamento { ConcentricaVersoAlto = concentricaVersoAlto };
        return ripetizioni.Select(r => Salto.FinoAlloStacco(segnale, r, p, massaSistemaKg)).ToList();
    }

    /// <summary>Spostamenti dalla posizione iniziale per le serie salvate prima della 1.0.12; NaN senza campioni.</summary>
    public static IReadOnlyList<(double Discesa, double Salita, double Totale)> DallaPosizioneIniziale(IReadOnlyList<Campione> campioni,
        IReadOnlyList<Ripetizione> ripetizioni, bool concentricaVersoAlto, bool iniziaConEccentrica) =>
        campioni.Count < 2
            ? ripetizioni.Select(_ => (double.NaN, double.NaN, double.NaN)).ToList()
            : PosizioneIniziale.Misura(ElaborazioneSegnale.Elabora(campioni), ripetizioni, concentricaVersoAlto, iniziaConEccentrica);
}
