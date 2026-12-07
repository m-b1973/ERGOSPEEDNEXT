using ErgoSpeed.Analysis.Segnale;

namespace ErgoSpeed.Analysis.Ripetizioni;

public enum MetricaPrincipale { Mpv, VelocitaMedia }

public sealed record Ripetizione(int Numero, MisureFase Concentrica, MisurePropulsive Propulsiva, MisureFase? Eccentrica)
{
    public double Valore(MetricaPrincipale metrica) =>
        metrica == MetricaPrincipale.Mpv ? Propulsiva.MpvMs : Concentrica.VelocitaMediaMs;
}

public static class AnalisiSerie
{
    /// <summary>
    /// Calcola le ripetizioni di una serie. Se tempoCorrenteS è indicato (modalità dal vivo), aggiunge un
    /// campione fermo all'ultima posizione fino a quell'istante (il sensore non invia dati se il filo non si
    /// muove) e conta solo le fasi chiuse.
    /// </summary>
    public static IReadOnlyList<Ripetizione> Analizza(IReadOnlyList<Campione> campioni, ParametriRilevamento p,
        double massaSistemaKg, double? tempoCorrenteS = null)
    {
        bool dalVivo = tempoCorrenteS is not null;
        IReadOnlyList<Campione> dati = campioni;
        if (dalVivo && campioni.Count > 0 && tempoCorrenteS!.Value > campioni[^1].TempoS)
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
                eccentrica is null ? null : CalcoloMisure.MisuraFase(segnale, eccentrica, p)));
        }
        return ripetizioni;
    }
}
