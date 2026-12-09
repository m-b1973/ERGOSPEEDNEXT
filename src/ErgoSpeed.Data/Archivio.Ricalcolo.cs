using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Data;

public sealed partial class Archivio
{
    /// <summary>
    /// Calcola le metriche estese delle serie salvate prima della migrazione 5, ricostruendo le fasi dai campioni grezzi.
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
            IReadOnlyList<RipetizioneArchiviata> ripetizioni;
            try
            {
                var serie = LeggiSerie(id);
                ripetizioni = serie.Ripetizioni;
                var sessione = LeggiSessione(serie.SessioneId);
                if (esercizi.TryGetValue(serie.EsercizioId, out var esercizio))
                {
                    double massa = serie.CaricoKg + esercizio.QuotaMassaCorporea * sessione.MassaCorporeaKg;
                    misure.AddRange(RicostruzioneFasi.Dinamiche(serie.Campioni,
                        serie.Ripetizioni.Select(x => x.Misure).ToList(), esercizio.ConcentricaVersoAlto, massa));
                }
            }
            catch (Exception e) when (e is InvalidDataException or EndOfStreamException or NotSupportedException
                                          or ArgumentException or IndexOutOfRangeException)
            {
                // campioni illeggibili: la serie resta senza metriche estese, ma viene segnata per non riprovarci a ogni avvio
                misure.Clear();
                ripetizioni = LeggiSerie(id, conCampioni: false).Ripetizioni;
            }
            ScriviDinamiche(id, ripetizioni, misure);
            if (misure.Any(m => m.Item1 is not null)) ricalcolate++;
        }
        return ricalcolate;
    }

    private void ScriviDinamiche(long serieId, IReadOnlyList<RipetizioneArchiviata> ripetizioni,
        IReadOnlyList<(MisureDinamiche? Salita, MisureDinamiche? Discesa)> misure)
    {
        using var c = Apri();
        using var t = c.BeginTransaction();
        string assegnazioni = string.Join(", ", new[] { "Con", "Ecc" }
            .SelectMany(f => MisureDinamiche.Nomi.Select((n, i) => $"{f}{n} = $" + (f == "Con" ? "c" : "e") + i)));
        for (int k = 0; k < ripetizioni.Count; k++)
        {
            var (salita, discesa) = k < misure.Count ? misure[k] : (null, null);
            var parametri = new List<(string, object?)> { ("$s", serieId), ("$n", ripetizioni[k].Misure.Numero) };
            parametri.AddRange(Dinamica(salita).Select((v, i) => ("$c" + i, Finito(v))));
            parametri.AddRange(Dinamica(discesa).Select((v, i) => ("$e" + i, Finito(v))));
            using var cmd = Comando(c, t,
                $"UPDATE Ripetizione SET {assegnazioni}, DinamicaCalcolata = 1 WHERE SerieId = $s AND Numero = $n",
                [.. parametri]);
            cmd.ExecuteNonQuery();
        }
        t.Commit();
    }
}
