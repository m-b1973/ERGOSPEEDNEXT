namespace ErgoSpeed.Analysis.Profili;

/// <summary>Stime calcolate al momento dal profilo e dalla serie; non si salvano (§8).</summary>
public static class StimeProfilo
{
    /// <summary>
    /// Carico a cui la retta prevede questa velocità, in percentuale dell'1RM. Fuori da 0–150% (velocità sopra l'intercetta
    /// o molto sotto il MVT) la retta non vale più: assente.
    /// </summary>
    public static double PercentualeUnoRm(ProfiloCaricoVelocita profilo, double velocitaMs)
    {
        if (!double.IsFinite(velocitaMs) || profilo.B == 0 || !(profilo.UnoRmKg > 0)) return double.NaN;
        double carico = (velocitaMs - profilo.A) / profilo.B;
        double percentuale = carico / profilo.UnoRmKg * 100;
        return percentuale is >= 0 and <= 150 ? percentuale : double.NaN;
    }

    /// <summary>(v − MVT) ÷ calo medio per ripetizione dalla prima valida a questa; dalla terza valida, mai sotto 0.</summary>
    public static double RipetizioniRimaste(IReadOnlyList<double> velocitaValide, int indice, double mvtMs)
    {
        if (indice < 2 || indice >= velocitaValide.Count || !double.IsFinite(mvtMs)) return double.NaN;
        double calo = (velocitaValide[0] - velocitaValide[indice]) / indice;
        if (!(calo > 0)) return double.NaN;
        return Math.Max(0, (velocitaValide[indice] - mvtMs) / calo);
    }
}
