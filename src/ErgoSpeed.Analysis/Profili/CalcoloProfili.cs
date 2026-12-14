using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Analysis.Profili;

public sealed record PuntoCaricoVelocita(double CaricoKg, double VelocitaMs);

public sealed record ZonaPercentuale(int Percentuale, double CaricoKg, double VelocitaMs);

public sealed record ProfiloCaricoVelocita(MetricaPrincipale Metrica, double A, double B, double R2, double MvtMs,
    double UnoRmKg, double CaricoMinKg, double CaricoMaxKg, IReadOnlyList<PuntoCaricoVelocita> Punti)
{
    public double VelocitaPrevista(double caricoKg) => A + B * caricoKg;

    /// <summary>
    /// L0: carico a cui la retta prolungata arriva a velocità 0, cioè il carico massimo teorico in isometria (tenuto fermo,
    /// non sollevato). È un'estrapolazione oltre la MVT, quindi sempre più alto dell'1RM. NaN se la retta non scende.
    /// </summary>
    public double L0Kg => B < 0 ? -A / B : double.NaN;

    public bool Contiene(double caricoKg) => caricoKg >= CaricoMinKg && caricoKg <= CaricoMaxKg;

    /// <summary>Velocità della zona tra minPercento e maxPercento dell'1RM (§10): al carico più alto la velocità più bassa.</summary>
    public (double MinMs, double MaxMs) IntervalloVelocita(double minPercento, double maxPercento) =>
        (VelocitaPrevista(UnoRmKg * maxPercento / 100), VelocitaPrevista(UnoRmKg * minPercento / 100));

    /// <summary>Dal 40% al 100% dell'1RM a passi del 5%.</summary>
    public IReadOnlyList<ZonaPercentuale> TabellaZone() =>
        Enumerable.Range(0, 13)
            .Select(k => 40 + 5 * k)
            .Select(pct => new ZonaPercentuale(pct, UnoRmKg * pct / 100, VelocitaPrevista(UnoRmKg * pct / 100)))
            .ToList();
}

public sealed record PuntoForzaVelocita(double CaricoKg, double ForzaN, double VelocitaMs);

public sealed record ProfiloForzaVelocita(double F0N, double V0Ms, double PmaxW, double Sfv, double R2,
    double MassaCorporeaKg, double CaricoOttimaleKg, IReadOnlyList<PuntoForzaVelocita> Punti)
{
    public double F0NKg => F0N / MassaCorporeaKg;
    public double PmaxWKg => PmaxW / MassaCorporeaKg;

    /// <summary>
    /// Peso della parte di corpo compresa nella forza (quota dell'esercizio × massa corporea × g): con carico 0 l'atleta
    /// deve comunque vincerlo, quindi sotto questa forza non si scende. NaN se la quota è 0.
    /// </summary>
    public double PesoCorporeoN(double quotaMassaCorporea) =>
        quotaMassaCorporea > 0 ? quotaMassaCorporea * MassaCorporeaKg * Ripetizioni.CalcoloMisure.G : double.NaN;
}

public static class CalcoloProfili
{
    public const int CarichiMinimi = 3;

    public static ProfiloCaricoVelocita CaricoVelocita(IEnumerable<PuntoCaricoVelocita> punti, double mvtMs, MetricaPrincipale metrica)
    {
        var lista = punti.ToList();
        if (lista.Any(p => !double.IsFinite(p.CaricoKg) || !double.IsFinite(p.VelocitaMs)))
            throw new ArgumentException("Carichi o velocità non validi (NaN o infiniti): profilo non calcolabile.");
        var migliori = lista
            .GroupBy(p => Math.Round(p.CaricoKg, 2))
            .Select(g => g.MaxBy(p => p.VelocitaMs)!)
            .OrderBy(p => p.CaricoKg)
            .ToList();
        if (migliori.Count < CarichiMinimi)
            throw new ArgumentException($"Servono almeno {CarichiMinimi} carichi diversi per il profilo.");

        var r = Regressione.Lineare(migliori.Select(p => p.CaricoKg).ToList(), migliori.Select(p => p.VelocitaMs).ToList());
        if (r.Pendenza >= 0)
            throw new ArgumentException("La velocità non diminuisce con il carico: profilo non valido.");

        double unoRm = (mvtMs - r.Intercetta) / r.Pendenza;
        if (!double.IsFinite(unoRm) || unoRm <= 0)
            throw new ArgumentException(
                $"1RM stimato non valido ({unoRm:F1} kg): controllare la velocità minima (MVT) dell'esercizio.");

        return new ProfiloCaricoVelocita(metrica, r.Intercetta, r.Pendenza, r.R2, mvtMs,
            unoRm, migliori[0].CaricoKg, migliori[^1].CaricoKg, migliori);
    }

    public static ProfiloForzaVelocita ForzaVelocita(IEnumerable<PuntoForzaVelocita> punti, double massaCorporeaKg)
    {
        if (massaCorporeaKg <= 0)
            throw new ArgumentOutOfRangeException(nameof(massaCorporeaKg), "La massa corporea deve essere positiva.");

        var lista = punti.ToList();
        if (lista.Any(p => !double.IsFinite(p.CaricoKg) || !double.IsFinite(p.ForzaN) || !double.IsFinite(p.VelocitaMs)))
            throw new ArgumentException("Carichi, forze o velocità non validi (NaN o infiniti): profilo non calcolabile.");
        var migliori = lista
            .GroupBy(p => Math.Round(p.CaricoKg, 2))
            .Select(g => g.MaxBy(p => p.VelocitaMs)!)
            .OrderBy(p => p.CaricoKg)
            .ToList();
        if (migliori.Count < CarichiMinimi)
            throw new ArgumentException($"Servono almeno {CarichiMinimi} carichi diversi per il profilo.");

        var velocita = migliori.Select(p => p.VelocitaMs).ToList();
        var fv = Regressione.Lineare(velocita, migliori.Select(p => p.ForzaN).ToList());
        if (fv.Pendenza >= 0 || fv.Intercetta <= 0)
            throw new ArgumentException("La forza non diminuisce con la velocità: profilo forza-velocità non valido.");

        double f0 = fv.Intercetta, v0 = -f0 / fv.Pendenza;
        var cv = Regressione.Lineare(migliori.Select(p => p.CaricoKg).ToList(), velocita);
        double caricoOttimale = cv.Pendenza < 0 ? (v0 / 2 - cv.Intercetta) / cv.Pendenza : double.NaN;

        return new ProfiloForzaVelocita(f0, v0, f0 * v0 / 4, fv.Pendenza, fv.R2, massaCorporeaKg, caricoOttimale, migliori);
    }
}
