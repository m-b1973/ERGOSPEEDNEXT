using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Data;

namespace ErgoSpeed.Reports;

/// <summary>Contesto di ogni ripetizione di una serie: massa corporea, perdita e stime dal profilo (§8).</summary>
public static class ContestiMetriche
{
    public static IReadOnlyList<ContestoMetrica> DellaSerie(SerieSalvata serie, double massaCorporeaKg,
        ProfiloCaricoVelocita? profilo, double mvtMs)
    {
        var valide = new List<double>();
        var esito = new List<ContestoMetrica>(serie.Ripetizioni.Count);
        foreach (var r in serie.Ripetizioni)
        {
            double rimaste = double.NaN;
            double v = r.Misure.Valore(serie.Metrica);
            if (!r.Esclusa && double.IsFinite(v))
            {
                valide.Add(v);
                rimaste = StimeProfilo.RipetizioniRimaste(valide, valide.Count - 1, mvtMs);
            }
            double percentuale = profilo is null ? double.NaN
                : StimeProfilo.PercentualeUnoRm(profilo, r.Misure.Valore(profilo.Metrica));
            esito.Add(new ContestoMetrica(r.Misure, massaCorporeaKg, r.Perdita, percentuale, rimaste, serie.Metrica));
        }
        return esito;
    }
}
