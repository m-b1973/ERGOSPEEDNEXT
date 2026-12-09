using ErgoSpeed.Analysis.Segnale;

namespace ErgoSpeed.Analysis.Ripetizioni;

/// <summary>
/// Misure di una fase ricavate dall'accelerazione (§8, metriche estese). Tempi e spazi dall'inizio della fase.
/// In discesa forza e potenza sono quelle di frenata (positive quando l'atleta trattiene il carico).
/// </summary>
public sealed record MisureDinamiche(
    double AccelerazioneMediaMs2, double AccelerazioneMaxMs2, double TempoAccelerazioneMaxS, double SpazioAccelerazioneMaxMm,
    double ForzaMediaN, double ForzaMaxN, double TempoForzaMaxS, double SpazioForzaMaxMm,
    double PotenzaMediaW, double PotenzaMaxW, double TempoPotenzaMaxS, double SpazioPotenzaMaxMm,
    double LavoroJ, double ImpulsoNs, double RfdNs)
{
    public static IReadOnlyList<string> Nomi { get; } =
    [
        nameof(AccelerazioneMediaMs2), nameof(AccelerazioneMaxMs2), nameof(TempoAccelerazioneMaxS), nameof(SpazioAccelerazioneMaxMm),
        nameof(ForzaMediaN), nameof(ForzaMaxN), nameof(TempoForzaMaxS), nameof(SpazioForzaMaxMm),
        nameof(PotenzaMediaW), nameof(PotenzaMaxW), nameof(TempoPotenzaMaxS), nameof(SpazioPotenzaMaxMm),
        nameof(LavoroJ), nameof(ImpulsoNs), nameof(RfdNs),
    ];

    public IReadOnlyList<double> InOrdine() =>
    [
        AccelerazioneMediaMs2, AccelerazioneMaxMs2, TempoAccelerazioneMaxS, SpazioAccelerazioneMaxMm,
        ForzaMediaN, ForzaMaxN, TempoForzaMaxS, SpazioForzaMaxMm,
        PotenzaMediaW, PotenzaMaxW, TempoPotenzaMaxS, SpazioPotenzaMaxMm,
        LavoroJ, ImpulsoNs, RfdNs,
    ];

    public static MisureDinamiche DaOrdine(IReadOnlyList<double> v) =>
        new(v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7], v[8], v[9], v[10], v[11], v[12], v[13], v[14]);
}

public static class CalcoloDinamica
{
    /// <summary>
    /// v e a nel verso della fase; la forza usa l'accelerazione nel verso della salita (aSalita = a in salita, −a in
    /// discesa): F = m·(aSalita + g), P = F·v. Lavoro = Σ P·dt, impulso = Σ F·dt. RFD solo in salita.
    /// </summary>
    public static MisureDinamiche Misura(SegnaleFiltrato s, Fase f, ParametriRilevamento p, double massaSistemaKg)
    {
        double segno = (f.Verso == VersoFase.Concentrica) == p.ConcentricaVersoAlto ? 1 : -1;
        double versoSalita = f.Verso == VersoFase.Concentrica ? 1 : -1;
        double dt = 1 / s.Fs;
        int n = f.Fine - f.Inizio + 1;

        double piccoV = double.MinValue, aMax = double.MinValue, fMax = double.MinValue, pMax = double.MinValue;
        int iPiccoV = f.Inizio, iA = f.Inizio, iF = f.Inizio, iP = f.Inizio;
        double sommaF = 0, sommaP = 0;
        double forzaIniziale = double.NaN;
        for (int i = f.Inizio; i <= f.Fine; i++)
        {
            double v = s.VelocitaMs[i] * segno;
            double a = s.AccelerazioneMs2[i] * segno;
            double forza = massaSistemaKg * (a * versoSalita + CalcoloMisure.G);
            double potenza = forza * v;
            if (i == f.Inizio) forzaIniziale = forza;
            if (v > piccoV) { piccoV = v; iPiccoV = i; }
            if (a > aMax) { aMax = a; iA = i; }
            if (forza > fMax) { fMax = forza; iF = i; }
            if (potenza > pMax) { pMax = potenza; iP = i; }
            sommaF += forza;
            sommaP += potenza;
        }

        double Tempo(int i) => (i - f.Inizio) / s.Fs;
        double Spazio(int i) => Math.Abs(s.PosizioneM[i] - s.PosizioneM[f.Inizio]) * 1000;
        double tempoPicco = Tempo(iPiccoV);
        double rfd = f.Verso == VersoFase.Concentrica && Tempo(iF) > 0 ? (fMax - forzaIniziale) / Tempo(iF) : double.NaN;

        return new MisureDinamiche(
            tempoPicco > 0 ? piccoV / tempoPicco : double.NaN, aMax, Tempo(iA), Spazio(iA),
            sommaF / n, fMax, Tempo(iF), Spazio(iF),
            sommaP / n, pMax, Tempo(iP), Spazio(iP),
            sommaP * dt, sommaF * dt, rfd);
    }
}
