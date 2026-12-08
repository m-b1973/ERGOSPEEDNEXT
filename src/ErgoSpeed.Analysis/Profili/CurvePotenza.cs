namespace ErgoSpeed.Analysis.Profili;

/// <summary>Punto di una curva della potenza: X è la velocità (m/s) o il carico (kg).</summary>
public sealed record PuntoPotenza(double X, double PotenzaW);

/// <summary>Potenza misurata: forza media propulsiva × MPV della ripetizione usata per il carico.</summary>
public sealed record PuntoPotenzaMisurato(double CaricoKg, double VelocitaMs, double PotenzaW);

/// <summary>Curve della potenza ricavate dal profilo forza-velocità (§11, aggiunta dell'8 dicembre 2026).</summary>
public static class CurvePotenza
{
    public const int PuntiCurva = 60;

    /// <summary>P(v) = F0·v − (F0/V0)·v²; fuori da 0–V0 vale 0.</summary>
    public static double Potenza(ProfiloForzaVelocita fv, double velocitaMs) =>
        Math.Max(0, fv.F0N * velocitaMs - fv.F0N / fv.V0Ms * velocitaMs * velocitaMs);

    /// <summary>Potenza-velocità da 0 a V0, con il massimo Pmax a V0/2.</summary>
    public static IReadOnlyList<PuntoPotenza> PotenzaVelocita(ProfiloForzaVelocita fv, int punti = PuntiCurva) =>
        Enumerable.Range(0, punti + 1)
            .Select(k => fv.V0Ms * k / punti)
            .Select(v => new PuntoPotenza(v, Potenza(fv, v)))
            .ToList();

    /// <summary>
    /// Carico-potenza: velocità prevista dalla retta carico-velocità dei punti del profilo, P = F(v)·v. Da 0 kg al carico
    /// a cui la velocità si annulla; il massimo cade al carico ottimale. Vuota se la retta non scende.
    /// </summary>
    public static IReadOnlyList<PuntoPotenza> CaricoPotenza(ProfiloForzaVelocita fv, int punti = PuntiCurva)
    {
        if (fv.Punti.Count < 2) return [];
        var retta = Regressione.Lineare(fv.Punti.Select(p => p.CaricoKg).ToList(), fv.Punti.Select(p => p.VelocitaMs).ToList());
        if (!(retta.Pendenza < 0)) return [];
        double caricoMassimo = -retta.Intercetta / retta.Pendenza;
        if (!(caricoMassimo > 0)) return [];
        return Enumerable.Range(0, punti + 1)
            .Select(k => caricoMassimo * k / punti)
            .Select(c => new PuntoPotenza(c, Potenza(fv, retta.Intercetta + retta.Pendenza * c)))
            .ToList();
    }

    public static IReadOnlyList<PuntoPotenzaMisurato> PuntiMisurati(ProfiloForzaVelocita fv) =>
        fv.Punti.Select(p => new PuntoPotenzaMisurato(p.CaricoKg, p.VelocitaMs, p.ForzaN * p.VelocitaMs)).ToList();
}
