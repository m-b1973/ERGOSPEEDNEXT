using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Data;

public sealed partial class Archivio
{
    /// <summary>
    /// Calcola le metriche estese e gli spostamenti dalla posizione iniziale delle serie salvate prima delle migrazioni 5, 8 e 10 (che accorcia anche la salita dei salti allo stacco), ricostruendo le fasi dai campioni grezzi.
    /// Le serie senza campioni (importate da riepilogo) o con campioni illeggibili vengono solo segnate, così l'avvio non
    /// si blocca e la serie resta con "–". Usa la direzione e la quota di massa corporea attuali dell'esercizio: se sono
    /// cambiate dopo la registrazione, le forze ricalcolate non corrispondono a quelle di allora. Restituisce il numero di
    /// serie ricalcolate.
    /// </summary>
    public int RicalcolaMetricheEstese()
    {
        var daFare = new List<long>();
        using (var c = Apri())
        using (var cmd = Comando(c, null, "SELECT DISTINCT SerieId FROM Ripetizione WHERE DinamicaCalcolata = 0"))
        using (var r = cmd.ExecuteReader())
            while (r.Read()) daFare.Add(r.GetInt64(0));
        if (daFare.Count == 0) return 0;

        var esercizi = Esercizi().ToDictionary(e => e.Id);
        int ricalcolate = 0;
        foreach (long id in daFare)
        {
            var misure = new List<(MisureDinamiche?, MisureDinamiche?)>();
            var daIniziale = new List<(double, double, double)>();
            IReadOnlyList<RipetizioneArchiviata> ripetizioni;
            try
            {
                var serie = LeggiSerie(id);
                ripetizioni = serie.Ripetizioni;
                var sessione = LeggiSessione(serie.SessioneId);
                if (esercizi.TryGetValue(serie.EsercizioId, out var esercizio))
                {
                    double massa = serie.CaricoKg + esercizio.QuotaMassaCorporea * sessione.MassaCorporeaKg;
                    IReadOnlyList<Ripetizione> rilevate = serie.Ripetizioni.Select(x => x.Misure).ToList();
                    daIniziale.AddRange(RicostruzioneFasi.DallaPosizioneIniziale(serie.Campioni, rilevate,
                        esercizio.ConcentricaVersoAlto, esercizio.IniziaConEccentrica));
                    rilevate = RicostruzioneFasi.FinoAlloStacco(serie.Campioni,
                        rilevate.Select((r, i) => r with { ConcentricoOltreInizialeMm = daIniziale[i].Item2 }).ToList(),
                        esercizio.ConcentricaVersoAlto, massa);
                    rilevate = RicostruzioneFasi.ConInversione(serie.Campioni, rilevate, esercizio.ConcentricaVersoAlto);
                    rilevate = RicostruzioneFasi.ConVelocitaMedie(serie.Campioni, rilevate);
                    misure.AddRange(RicostruzioneFasi.Dinamiche(serie.Campioni, rilevate, esercizio.ConcentricaVersoAlto, massa));
                    ripetizioni = serie.Ripetizioni.Select((r, i) => r with { Misure = rilevate[i] }).ToList();
                }
            }
            catch (Exception e) when (e is InvalidDataException or EndOfStreamException or NotSupportedException
                                          or ArgumentException or IndexOutOfRangeException)
            {
                // campioni illeggibili: la serie resta senza metriche estese, ma viene segnata per non riprovarci a ogni avvio
                misure.Clear();
                daIniziale.Clear();
                ripetizioni = LeggiSerie(id, conCampioni: false).Ripetizioni;
            }
            ScriviDinamiche(id, ripetizioni, misure, daIniziale);
            if (misure.Any(m => m.Item1 is not null)) ricalcolate++;
        }
        return ricalcolate;
    }

    private void ScriviDinamiche(long serieId, IReadOnlyList<RipetizioneArchiviata> ripetizioni,
        IReadOnlyList<(MisureDinamiche? Salita, MisureDinamiche? Discesa)> misure,
        IReadOnlyList<(double Discesa, double Salita, double Totale)> daIniziale)
    {
        using var c = Apri();
        using var t = c.BeginTransaction();
        string assegnazioni = string.Join(", ", new[] { "Con", "Ecc" }
            .SelectMany(f => MisureDinamiche.Nomi.Select((n, i) => $"{f}{n} = $" + (f == "Con" ? "c" : "e") + i)));
        for (int k = 0; k < ripetizioni.Count; k++)
        {
            var (salita, discesa) = k < misure.Count ? misure[k] : (null, null);
            var m = ripetizioni[k].Misure;
            var parametri = new List<(string, object?)>
            {
                ("$s", serieId), ("$n", m.Numero), ("$am", Finito(m.Concentrica.AmpiezzaMm)), ("$du", Finito(m.Concentrica.DurataS)),
                ("$vm", Finito(m.Concentrica.VelocitaMediaMs)), ("$pp", Finito(m.Propulsiva.PercentualePropulsiva)),
                ("$ai", Finito(m.AnticipoInversioneS)), ("$ve", Finito(m.Eccentrica?.VelocitaMediaMs ?? double.NaN)),
            };
            var (fondo, oltre, totale) = k < daIniziale.Count ? daIniziale[k] : (double.NaN, double.NaN, double.NaN);
            parametri.Add(("$di", Finito(fondo)));
            parametri.Add(("$oi", Finito(oltre)));
            parametri.Add(("$to", Finito(totale)));
            parametri.AddRange(Dinamica(salita).Select((v, i) => ("$c" + i, Finito(v))));
            parametri.AddRange(Dinamica(discesa).Select((v, i) => ("$e" + i, Finito(v))));
            using var cmd = Comando(c, t,
                $"UPDATE Ripetizione SET {assegnazioni}, EccDaInizialeMm = $di, ConOltreInizialeMm = $oi, EccAmpiezzaMm = COALESCE($to, EccAmpiezzaMm), " +
                "ConAmpiezzaMm = $am, ConDurataS = $du, ConVelocitaMediaMs = $vm, EccVelocitaMediaMs = COALESCE($ve, EccVelocitaMediaMs), PropPercentuale = $pp, ConAnticipoInversioneS = $ai, DinamicaCalcolata = 1 " +
                "WHERE SerieId = $s AND Numero = $n",
                [.. parametri]);
            cmd.ExecuteNonQuery();
        }
        t.Commit();
    }
}
