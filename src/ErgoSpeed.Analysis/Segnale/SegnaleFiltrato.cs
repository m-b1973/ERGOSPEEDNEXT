namespace ErgoSpeed.Analysis.Segnale;

/// <summary>Segnale a passo costante 1/Fs: posizione (m), velocità (m/s), accelerazione (m/s²).</summary>
public sealed class SegnaleFiltrato(double t0, double fs, double[] posizioneM, double[] velocitaMs, double[] accelerazioneMs2)
{
    public static SegnaleFiltrato Vuoto { get; } = new(0, 1000, [], [], []);

    public double T0 { get; } = t0;
    public double Fs { get; } = fs;
    public double[] PosizioneM { get; } = posizioneM;
    public double[] VelocitaMs { get; } = velocitaMs;
    public double[] AccelerazioneMs2 { get; } = accelerazioneMs2;
    public int Lunghezza => PosizioneM.Length;

    public double Tempo(int indice) => T0 + indice / Fs;
}
