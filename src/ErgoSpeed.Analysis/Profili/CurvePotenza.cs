namespace ErgoSpeed.Analysis.Profili;

/// <summary>Punto di una curva della potenza: X è la velocità (m/s) o il carico (kg).</summary>
public sealed record PuntoPotenza(double X, double PotenzaW);

/// <summary>Potenza misurata: forza media propulsiva × MPV della ripetizione usata per il carico.</summary>
public sealed record PuntoPotenzaMisurato(double CaricoKg, double VelocitaMs, double PotenzaW);

/// <summary>Punto del grafico di sintesi: a una velocità, il carico extra previsto e la potenza.</summary>
public sealed record PuntoSintesi(double VelocitaMs, double CaricoExtraKg, double PotenzaW, double ForzaN);

/// <summary>Curve della potenza ricavate dal profilo forza-velocità (§11, aggiunta dell'8 dicembre 2026).</summary>
public static class CurvePotenza
{
    public const int PuntiCurva = 60;

    /// <summary>P(v) = F0·v − (F0/V0)·v²; fuori da 0–V0 vale 0.</summary>
    public static double Potenza(ProfiloForzaVelocita fv, double velocitaMs) =>
        Math.Max(0, fv.F0N * velocitaMs - fv.F0N / fv.V0Ms * velocitaMs * velocitaMs);

    /// <summary>F(v) = F0·(1 − v/V0), mai sotto 0.</summary>
    public static double Forza(ProfiloForzaVelocita fv, double velocitaMs) => Math.Max(0, fv.F0N * (1 - velocitaMs / fv.V0Ms));

    /// <summary>Retta carico extra → velocità dei punti del profilo (v = intercetta + pendenza·carico); null se non scende.</summary>
    public static RisultatoRegressione? RettaCarico(ProfiloForzaVelocita fv)
    {
        if (fv.Punti.Count < 2) return null;
        try
        {
            var retta = Regressione.Lineare(fv.Punti.Select(p => p.CaricoKg).ToList(), fv.Punti.Select(p => p.VelocitaMs).ToList());
            return retta.Pendenza < 0 ? retta : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>
    /// Velocità più alta che l'atleta raggiunge davvero: quella con carico extra 0 (nello squat, il solo peso corporeo),
    /// dalla retta carico-velocità. Non supera V0, che è teorica. Senza retta valida si usa V0.
    /// </summary>
    public static double VelocitaSoloCorpo(ProfiloForzaVelocita fv) =>
        RettaCarico(fv) is { } r && r.Intercetta > 0 ? Math.Min(r.Intercetta, fv.V0Ms) : fv.V0Ms;

    /// <summary>
    /// Potenza-velocità da 0 (carico isometrico, P = 0) alla velocità con carico extra 0: oltre servirebbe un carico più
    /// leggero del corpo, che non si può avere.
    /// </summary>
    public static IReadOnlyList<PuntoPotenza> PotenzaVelocita(ProfiloForzaVelocita fv, int punti = PuntiCurva)
    {
        double massima = VelocitaSoloCorpo(fv);
        return Enumerable.Range(0, punti + 1)
            .Select(k => massima * k / punti)
            .Select(v => new PuntoPotenza(v, Potenza(fv, v)))
            .ToList();
    }

    /// <summary>
    /// Il punto più alto della curva potenza-velocità disegnata: Pmax a V0/2 se è raggiungibile, altrimenti la potenza con il
    /// solo corpo. Teorica dice quale dei due.
    /// </summary>
    public static (double VelocitaMs, double PotenzaW, bool Teorica) MassimoRaggiungibile(ProfiloForzaVelocita fv)
    {
        double massima = VelocitaSoloCorpo(fv);
        return fv.V0Ms / 2 <= massima
            ? (fv.V0Ms / 2, fv.PmaxW, true)
            : (massima, Potenza(fv, massima), false);
    }

    /// <summary>
    /// Carico-potenza: velocità prevista dalla retta carico-velocità dei punti del profilo, P = F(v)·v. Da 0 kg extra al
    /// carico a cui la velocità si annulla; il massimo cade al carico ottimale. X è il carico extra. Vuota se la retta non scende.
    /// </summary>
    public static IReadOnlyList<PuntoPotenza> CaricoPotenza(ProfiloForzaVelocita fv, int punti = PuntiCurva)
    {
        if (RettaCarico(fv) is not { } retta) return [];
        double caricoMassimo = -retta.Intercetta / retta.Pendenza;
        if (!(caricoMassimo > 0)) return [];
        return Enumerable.Range(0, punti + 1)
            .Select(k => caricoMassimo * k / punti)
            .Select(c => new PuntoPotenza(c, Potenza(fv, retta.Intercetta + retta.Pendenza * c)))
            .ToList();
    }

    /// <summary>
    /// Sintesi: dalla velocità 0 (carico massimo teorico) a quella con il solo corpo, il carico extra previsto dalla retta
    /// carico-velocità, la potenza e la forza del profilo. Vuota se la retta non scende.
    /// </summary>
    public static IReadOnlyList<PuntoSintesi> Sintesi(ProfiloForzaVelocita fv, int punti = PuntiCurva)
    {
        if (RettaCarico(fv) is not { } retta) return [];
        double massima = VelocitaSoloCorpo(fv);
        return Enumerable.Range(0, punti + 1)
            .Select(k => massima * k / punti)
            .Select(v => new PuntoSintesi(v, (v - retta.Intercetta) / retta.Pendenza, Potenza(fv, v), Forza(fv, v)))
            .ToList();
    }

    public static IReadOnlyList<PuntoPotenzaMisurato> PuntiMisurati(ProfiloForzaVelocita fv) =>
        fv.Punti.Select(p => new PuntoPotenzaMisurato(p.CaricoKg, p.VelocitaMs, p.ForzaN * p.VelocitaMs)).ToList();
}
