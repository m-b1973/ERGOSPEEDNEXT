using ErgoSpeed.Analysis.Segnale;

namespace ErgoSpeed.Analysis.Ripetizioni;

public enum MetricaPrincipale { Mpv, VelocitaMedia }

public sealed record Ripetizione(int Numero, MisureFase Concentrica, MisurePropulsive Propulsiva, MisureFase? Eccentrica)
{
    public double Valore(MetricaPrincipale metrica) =>
        metrica == MetricaPrincipale.Mpv ? Propulsiva.MpvMs : Concentrica.VelocitaMediaMs;

    /// <summary>Misure da accelerazione della salita; null nelle serie importate da riepilogo.</summary>
    public MisureDinamiche? DinamicaConcentrica { get; init; }

    /// <summary>Misure da accelerazione della discesa; null senza discesa o nelle serie importate.</summary>
    public MisureDinamiche? DinamicaEccentrica { get; init; }
}

public static class AnalisiSerie
{
    /// <summary>
    /// Calcola le ripetizioni di una serie. Se tempoCorrenteS è indicato (modalità dal vivo) conta solo le fasi
    /// chiuse. Il sensore invia un campione per millimetro, o uno ogni 0,224 s da fermo, consegnandoli a gruppi
    /// di 8: se da più di AttesaCampioneFermoS non arrivano campioni, il filo è fermo e si aggiunge un campione
    /// all'ultima posizione fino a tempoCorrenteS, così l'ultima fase si chiude senza aspettare il gruppo successivo.
    /// </summary>
    public static IReadOnlyList<Ripetizione> Analizza(IReadOnlyList<Campione> campioni, ParametriRilevamento p,
        double massaSistemaKg, double? tempoCorrenteS = null)
    {
        bool dalVivo = tempoCorrenteS is not null;
        IReadOnlyList<Campione> dati = campioni;
        if (dalVivo && campioni.Count > 0 && tempoCorrenteS!.Value - campioni[^1].TempoS > p.AttesaCampioneFermoS)
            dati = [.. campioni, new Campione(tempoCorrenteS.Value, campioni[^1].PosizioneMm)];

        var segnale = ElaborazioneSegnale.Elabora(dati);
        var fasi = RilevatoreFasi.Trova(segnale, p, soloChiuse: dalVivo);

        var ripetizioni = new List<Ripetizione>();
        for (int k = 0; k < fasi.Count; k++)
        {
            if (fasi[k].Verso != VersoFase.Concentrica) continue;
            int vicina = p.IniziaConEccentrica ? k - 1 : k + 1;
            Fase? eccentrica = vicina >= 0 && vicina < fasi.Count && fasi[vicina].Verso == VersoFase.Eccentrica
                ? fasi[vicina]
                : null;

            ripetizioni.Add(new Ripetizione(
                ripetizioni.Count + 1,
                CalcoloMisure.MisuraFase(segnale, fasi[k], p),
                CalcoloMisure.MisuraPropulsiva(segnale, fasi[k], p, massaSistemaKg),
                eccentrica is null ? null : CalcoloMisure.MisuraFase(segnale, eccentrica, p))
            {
                DinamicaConcentrica = CalcoloDinamica.Misura(segnale, fasi[k], p, massaSistemaKg),
                DinamicaEccentrica = eccentrica is null ? null : CalcoloDinamica.Misura(segnale, eccentrica, p, massaSistemaKg),
            });
        }
        return ripetizioni;
    }
}
