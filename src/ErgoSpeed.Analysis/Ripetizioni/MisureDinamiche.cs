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
    /// Sotto questo intervallo l'RFD resta vuota: il filtro a 10 Hz smussa le variazioni di forza più rapide di
    /// 50–100 ms, e vicino all'inversione il sensore (un campione ogni mm) dà pochissimi punti veri.
    /// </summary>
    public const double IntervalloMinimoRfdS = 0.1;

    /// <summary>
    /// L'RFD di frenata resta vuota se la forza massima non arriva a questa quota del peso del sistema: scendendo piano la
    /// forza oscilla intorno al peso (fino a 1,16 volte nelle prove) e la pendenza tra due oscillazioni è casuale.
    /// </summary>
    public const double QuotaPesoMinimaFrenata = 1.2;

    /// <summary>
    /// v e a nel verso della fase; la forza usa l'accelerazione nel verso della salita (aSalita = a in salita, −a in
    /// discesa): F = m·(aSalita + g), P = F·v. Lavoro = Σ P·dt, impulso = Σ F·dt. RFD in salita: dall'inizio della
    /// fase alla forza massima; in discesa è l'RFD di frenata: dalla forza minima alla forza massima che la segue.
    /// Vuote se l'intervallo è sotto <see cref="IntervalloMinimoRfdS"/>; quella di frenata anche se la frenata è
    /// debole (<see cref="QuotaPesoMinimaFrenata"/>).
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
        var forze = new double[n];
        for (int i = f.Inizio; i <= f.Fine; i++)
        {
            double v = s.VelocitaMs[i] * segno;
            double a = s.AccelerazioneMs2[i] * segno;
            double forza = massaSistemaKg * (a * versoSalita + CalcoloMisure.G);
            double potenza = forza * v;
            forze[i - f.Inizio] = forza;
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
        double rfd = f.Verso == VersoFase.Concentrica
            ? Rfd(forze, 0, iF - f.Inizio, s.Fs)
            : RfdDiFrenata(forze, s.Fs, massaSistemaKg * CalcoloMisure.G);

        return new MisureDinamiche(
            tempoPicco > 0 ? piccoV / tempoPicco : double.NaN, aMax, Tempo(iA), Spazio(iA),
            sommaF / n, fMax, Tempo(iF), Spazio(iF),
            sommaP / n, pMax, Tempo(iP), Spazio(iP),
            sommaP * dt, sommaF * dt, rfd);
    }

    /// <summary>(forza a j − forza a i) ÷ tempo tra i e j; NaN se il tempo è sotto <see cref="IntervalloMinimoRfdS"/>.</summary>
    private static double Rfd(double[] forze, int i, int j, double fs)
    {
        double tempo = (j - i) / fs;
        return tempo >= IntervalloMinimoRfdS - 1e-9 ? (forze[j] - forze[i]) / tempo : double.NaN;
    }

    /// <summary>Dalla forza minima della discesa (scarico) alla forza massima che viene dopo (frenata).</summary>
    private static double RfdDiFrenata(double[] forze, double fs, double pesoN)
    {
        int iMin = 0;
        for (int i = 1; i < forze.Length; i++) if (forze[i] < forze[iMin]) iMin = i;
        int iMax = iMin;
        for (int i = iMin + 1; i < forze.Length; i++) if (forze[i] > forze[iMax]) iMax = i;
        return forze[iMax] >= QuotaPesoMinimaFrenata * pesoN ? Rfd(forze, iMin, iMax, fs) : double.NaN;
    }
}
