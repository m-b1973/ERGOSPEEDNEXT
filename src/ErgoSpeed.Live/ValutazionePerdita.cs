using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Live;

public static class ValutazionePerdita
{
    /// <summary>
    /// Perdita di velocità di ogni ripetizione rispetto alle precedenti non escluse (o al profilo, se valido).
    /// Le escluse hanno Perdita null e non entrano nel riferimento.
    /// </summary>
    public static IReadOnlyList<RipetizioneDalVivo> Valuta(IReadOnlyList<Ripetizione> misure, IReadOnlySet<int> escluse,
        ImpostazioniSerie impostazioni)
    {
        var valori = new List<double>();
        var risultato = new List<RipetizioneDalVivo>(misure.Count);
        foreach (var m in misure)
        {
            if (escluse.Contains(m.Numero))
            {
                risultato.Add(new RipetizioneDalVivo(m, true, null));
                continue;
            }
            valori.Add(m.Valore(impostazioni.Metrica));
            var perdita = PerditaVelocita.Valuta(valori, impostazioni.Profilo, impostazioni.CaricoKg, impostazioni.Metrica,
                impostazioni.Perdita, impostazioni.ZonaObiettivo);
            risultato.Add(new RipetizioneDalVivo(m, false, perdita));
        }
        return risultato;
    }
}
