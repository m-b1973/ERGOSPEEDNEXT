namespace ErgoSpeed.Analysis.Ripetizioni;

public enum VersoFase { Concentrica, Eccentrica }

public sealed record ParametriRilevamento
{
    public double AmpiezzaMinimaMm { get; init; } = 100;
    public double DurataMinimaS { get; init; } = 0.15;
    public double SogliaVelocitaMs { get; init; } = 0.05;
    public double FermoFineFaseS { get; init; } = 0.10;
    /// <summary>
    /// Dal vivo: tempo senza nuovi campioni dopo il quale il filo si considera fermo. Il sensore consegna i campioni
    /// a gruppi di 8 (8 mm): a 0,05 m/s un gruppo arriva ogni 160 ms, quindi l'attesa deve superare quel valore.
    /// </summary>
    public double AttesaCampioneFermoS { get; init; } = 0.20;
    /// <summary>true: la fase concentrica corrisponde a un aumento della posizione (filo che esce).</summary>
    public bool ConcentricaVersoAlto { get; init; } = true;
    /// <summary>true: ogni ripetizione abbina la concentrica all'eccentrica che la precede (es. squat).</summary>
    public bool IniziaConEccentrica { get; init; } = true;
}

/// <summary>Una fase valida: indici (compresi) nel segnale filtrato.</summary>
public sealed record Fase(VersoFase Verso, int Inizio, int Fine);
