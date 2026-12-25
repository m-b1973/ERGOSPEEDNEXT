using ErgoSpeed.Analysis.Segnale;

namespace ErgoSpeed.Analysis.Ripetizioni;

public sealed record MisureFase(VersoFase Verso, double InizioS, double AmpiezzaMm, double DurataS,
    double VelocitaMediaMs, double VelocitaPiccoMs, double TempoAlPiccoS, double PosizionePiccoMm);

public sealed record MisurePropulsive(double DurataPropulsivaS, double PercentualePropulsiva, double MpvMs,
    double ForzaMediaN, double PotenzaMediaW, double PotenzaPiccoW);

public static class CalcoloMisure
{
    public const double G = 9.81;

    public static MisureFase MisuraFase(SegnaleFiltrato s, Fase f, ParametriRilevamento p)
    {
        double segno = SegnoFisico(f, p);
        double picco = double.MinValue;
        int iPicco = f.Inizio;
        for (int i = f.Inizio; i <= f.Fine; i++)
        {
            double v = s.VelocitaMs[i] * segno;
            if (v > picco) { picco = v; iPicco = i; }
        }
        double spazioM = Math.Abs(s.PosizioneM[f.Fine] - s.PosizioneM[f.Inizio]), durata = (f.Fine - f.Inizio) / s.Fs;
        return new MisureFase(
            f.Verso,
            s.Tempo(f.Inizio),
            spazioM * 1000,
            durata,
            // spostamento ÷ tempo, dall'inizio alla fine della fase (scelta dell'utente, 1.0.28)
            durata > 0 ? spazioM / durata : 0,
            picco,
            (iPicco - f.Inizio) / s.Fs,
            Math.Abs(s.PosizioneM[iPicco] - s.PosizioneM[f.Inizio]) * 1000);
    }

    /// <summary>
    /// Fase propulsiva: dall'inizio della fase al primo istante, dopo il picco di velocità,
    /// in cui l'accelerazione (nel verso della fase) scende sotto −g; altrimenti fino alla fine.
    /// Forza = massa del sistema × (a + g); potenza = forza × velocità.
    /// </summary>
    public static MisurePropulsive MisuraPropulsiva(SegnaleFiltrato s, Fase f, ParametriRilevamento p, double massaSistemaKg)
    {
        double segno = SegnoFisico(f, p);
        int iPicco = f.Inizio;
        double picco = double.MinValue;
        for (int i = f.Inizio; i <= f.Fine; i++)
        {
            double v = s.VelocitaMs[i] * segno;
            if (v > picco) { picco = v; iPicco = i; }
        }

        int fineProp = f.Fine;
        for (int i = iPicco; i <= f.Fine; i++)
        {
            if (s.AccelerazioneMs2[i] * segno < -G) { fineProp = i; break; }
        }

        double sommaV = 0, sommaF = 0, sommaP = 0, piccoP = double.MinValue;
        for (int i = f.Inizio; i <= fineProp; i++)
        {
            double v = s.VelocitaMs[i] * segno;
            double forza = massaSistemaKg * (s.AccelerazioneMs2[i] * segno + G);
            double potenza = forza * v;
            sommaV += v;
            sommaF += forza;
            sommaP += potenza;
            piccoP = Math.Max(piccoP, potenza);
        }

        int campioni = fineProp - f.Inizio + 1;
        double durataProp = (fineProp - f.Inizio) / s.Fs;
        double durataFase = (f.Fine - f.Inizio) / s.Fs;
        return new MisurePropulsive(durataProp, durataFase > 0 ? durataProp / durataFase : 0,
            sommaV / campioni, sommaF / campioni, sommaP / campioni, piccoP);
    }

    /// <summary>+1 se la fase va verso posizioni crescenti, −1 altrimenti.</summary>
    private static double SegnoFisico(Fase f, ParametriRilevamento p) =>
        (f.Verso == VersoFase.Concentrica) == p.ConcentricaVersoAlto ? 1 : -1;
}
