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

    /// <summary>
    /// V media di salita e discesa come spostamento ÷ durata per le serie salvate prima della 1.0.28; senza campioni resta quella
    /// salvata. Lo spostamento si rilegge dal segnale: quello salvato della discesa arriva al punto più basso, oltre la fine della fase.
    /// </summary>
    public static IReadOnlyList<Ripetizione> ConVelocitaMedie(IReadOnlyList<Campione> campioni, IReadOnlyList<Ripetizione> ripetizioni)
    {
        if (campioni.Count < 2) return ripetizioni;
        var segnale = ElaborazioneSegnale.Elabora(campioni);
        MisureFase Corretta(MisureFase f)
        {
            if (!double.IsFinite(f.InizioS) || !double.IsFinite(f.DurataS)) return f;
            int inizio = (int)Math.Round((f.InizioS - segnale.T0) * segnale.Fs);
            int fine = inizio + (int)Math.Round(f.DurataS * segnale.Fs);
            if (inizio < 0 || fine >= segnale.Lunghezza || fine <= inizio) return f;
            return f with
            {
                VelocitaMediaMs = Math.Abs(segnale.PosizioneM[fine] - segnale.PosizioneM[inizio]) / ((fine - inizio) / segnale.Fs),
            };
        }
        return ripetizioni.Select(r => r with
        {
            Concentrica = Corretta(r.Concentrica),
            Eccentrica = r.Eccentrica is { } e ? Corretta(e) : null,
        }).ToList();
    }

    /// <summary>Tempo tra l'inversione e l'inizio della salita per le serie salvate prima della migrazione 13; 0 senza campioni.</summary>
    public static IReadOnlyList<Ripetizione> ConInversione(IReadOnlyList<Campione> campioni, IReadOnlyList<Ripetizione> ripetizioni,
        bool concentricaVersoAlto)
    {
        if (campioni.Count < 2) return ripetizioni;
        var segnale = ElaborazioneSegnale.Elabora(campioni);
        return ripetizioni.Select(r => r with { AnticipoInversioneS = Inversione.AnticipoS(segnale, r, concentricaVersoAlto) }).ToList();
    }

    /// <summary>Spostamenti dalla posizione iniziale per le serie salvate prima della 1.0.12; NaN senza campioni.</summary>
    public static IReadOnlyList<(double Discesa, double Salita, double Totale)> DallaPosizioneIniziale(IReadOnlyList<Campione> campioni,
        IReadOnlyList<Ripetizione> ripetizioni, bool concentricaVersoAlto, bool iniziaConEccentrica) =>
        campioni.Count < 2
            ? ripetizioni.Select(_ => (double.NaN, double.NaN, double.NaN)).ToList()
            : PosizioneIniziale.Misura(ElaborazioneSegnale.Elabora(campioni), ripetizioni, concentricaVersoAlto, iniziaConEccentrica);
}
