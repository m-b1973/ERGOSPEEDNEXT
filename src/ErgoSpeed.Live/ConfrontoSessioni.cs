using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;

namespace ErgoSpeed.Live;

/// <summary>Un carico nel confronto; NaN dove una sessione non ha valori.</summary>
public sealed record RigaConfronto(double CaricoKg, double MiglioreA, double MiglioreB, double EccentricaA, double EccentricaB)
{
    public double DifferenzaMs => MiglioreB - MiglioreA;

    /// <summary>Frazione rispetto ad A (0,05 = 5%).</summary>
    public double DifferenzaPercento => MiglioreA > 0 ? (MiglioreB - MiglioreA) / MiglioreA : double.NaN;
}

public sealed record EsitoConfronto(RiepilogoSessione A, RiepilogoSessione B, MetricaPrincipale Metrica,
    IReadOnlyList<RigaConfronto> Righe);

/// <summary>Confronto tra due sessioni dello stesso atleta, per esercizio e carico (§13.4, aggiunta dell'8 dicembre 2026).</summary>
public sealed class ConfrontoSessioni(Archivio archivio)
{
    public EsitoConfronto Calcola(long sessioneA, long sessioneB, long esercizioId, MetricaPrincipale metrica)
    {
        var a = archivio.LeggiSessione(sessioneA);
        var b = archivio.LeggiSessione(sessioneB);
        if (a.AtletaId != b.AtletaId)
            throw new ArgumentException("Si possono confrontare solo sessioni dello stesso atleta.");

        var perA = PerCarico(sessioneA, esercizioId, metrica);
        var perB = PerCarico(sessioneB, esercizioId, metrica);
        var righe = perA.Keys.Union(perB.Keys).Order()
            .Select(c =>
            {
                var (migliA, eccA) = perA.TryGetValue(c, out var va) ? va : (double.NaN, double.NaN);
                var (migliB, eccB) = perB.TryGetValue(c, out var vb) ? vb : (double.NaN, double.NaN);
                return new RigaConfronto(c, migliA, migliB, eccA, eccB);
            })
            .ToList();
        return new EsitoConfronto(a, b, metrica, righe);
    }

    /// <summary>Per ogni carico dell'esercizio: migliore della metrica e velocità eccentrica media delle ripetizioni valide.</summary>
    private Dictionary<double, (double Migliore, double Eccentrica)> PerCarico(long sessione, long esercizioId,
        MetricaPrincipale metrica)
    {
        var ripetizioniPerCarico = new Dictionary<double, List<Ripetizione>>();
        foreach (var riepilogo in archivio.SerieDellaSessione(sessione).Where(s => s.EsercizioId == esercizioId))
        {
            var serie = archivio.LeggiSerie(riepilogo.Id);
            double carico = Math.Round(serie.CaricoKg, 2);
            if (!ripetizioniPerCarico.TryGetValue(carico, out var elenco)) ripetizioniPerCarico[carico] = elenco = [];
            elenco.AddRange(serie.Ripetizioni.Where(r => !r.Esclusa).Select(r => r.Misure));
        }
        return ripetizioniPerCarico.ToDictionary(kv => kv.Key, kv =>
        {
            var valori = kv.Value.Select(r => r.Valore(metrica)).Where(double.IsFinite).ToList();
            return (valori.Count > 0 ? valori.Max() : double.NaN, MisureEccentriche.VelocitaMedia(kv.Value));
        });
    }
}
