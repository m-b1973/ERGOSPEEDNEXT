using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;

namespace ErgoSpeed.Reports;

/// <summary>Contesto di ogni ripetizione di una serie: massa corporea, perdita e stime dal profilo (§8).</summary>
public static class ContestiMetriche
{
    public static IReadOnlyList<ContestoMetrica> DellaSerie(SerieSalvata serie, double massaCorporeaKg,
        ProfiloCaricoVelocita? profilo, double mvtMs) =>
        DelleRipetizioni(serie.Ripetizioni, serie.Metrica, massaCorporeaKg, profilo, mvtMs);

    public static IReadOnlyList<ContestoMetrica> DelleRipetizioni(IReadOnlyList<RipetizioneArchiviata> ripetizioni,
        MetricaPrincipale metrica, double massaCorporeaKg, ProfiloCaricoVelocita? profilo, double mvtMs)
    {
        var valide = new List<double>();
        var esito = new List<ContestoMetrica>(ripetizioni.Count);
        foreach (var r in ripetizioni)
        {
            double rimaste = double.NaN;
            double v = r.Misure.Valore(metrica);
            if (!r.Esclusa && double.IsFinite(v))
            {
                valide.Add(v);
                rimaste = StimeProfilo.RipetizioniRimaste(valide, valide.Count - 1, mvtMs);
            }
            double percentuale = profilo is null ? double.NaN
                : StimeProfilo.PercentualeUnoRm(profilo, r.Misure.Valore(profilo.Metrica));
            esito.Add(new ContestoMetrica(r.Misure, massaCorporeaKg, r.Perdita, percentuale, rimaste, metrica));
        }
        return esito;
    }

    /// <summary>
    /// Le stesse ripetizioni rimisurate con un altro filtro, solo per confronto; null dove non si riconoscono. Anche la perdita si
    /// rifà con quelle velocità: rispetto alla migliore fino a lì o, se la serie seguiva un profilo, alla stessa velocità prevista.
    /// </summary>
    public static IReadOnlyList<ContestoMetrica?> Rimisurate(SerieSalvata serie, IReadOnlyList<Ripetizione?> misure,
        double massaCorporeaKg, ProfiloCaricoVelocita? profilo, double mvtMs)
    {
        var trovate = new List<RipetizioneArchiviata>();
        double migliore = 0;
        for (int i = 0; i < misure.Count; i++)
        {
            if (misure[i] is not { } m) continue;
            var salvata = serie.Ripetizioni[i];
            double? perdita = null;
            if (!salvata.Esclusa && salvata.Perdita is { } p)
            {
                double v = m.Valore(serie.Metrica);
                migliore = Math.Max(migliore, v);
                double riferimento = serie.Riferimento == "profilo" ? salvata.Misure.Valore(serie.Metrica) / (1 - p) : migliore;
                perdita = riferimento > 0 ? (riferimento - v) / riferimento : 0;
            }
            trovate.Add(new RipetizioneArchiviata(m, salvata.Esclusa, perdita));
        }
        var contesti = DelleRipetizioni(trovate, serie.Metrica, massaCorporeaKg, profilo, mvtMs);
        int k = 0;
        return misure.Select(m => m is null ? null : contesti[k++]).ToList();
    }
}
