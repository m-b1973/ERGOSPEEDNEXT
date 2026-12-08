using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;

namespace ErgoSpeed.Live;

public static class ParametriEsercizio
{
    /// <summary>Parametri del rilevamento: verso e ampiezza dall'esercizio, soglie del §7 dalle impostazioni.</summary>
    public static ParametriRilevamento Da(Esercizio esercizio, ImpostazioniRilevamento rilevamento) => new()
    {
        AmpiezzaMinimaMm = esercizio.AmpiezzaMinimaMm,
        ConcentricaVersoAlto = esercizio.ConcentricaVersoAlto,
        IniziaConEccentrica = esercizio.IniziaConEccentrica,
        DurataMinimaS = rilevamento.DurataMinimaS,
        SogliaVelocitaMs = rilevamento.SogliaVelocitaMs,
        FermoFineFaseS = rilevamento.FermoFineFaseS,
    };
}
