namespace ErgoSpeed.Analysis.Ripetizioni;

public enum VersoFase { Concentrica, Eccentrica }

public sealed record ParametriRilevamento
{
    public double AmpiezzaMinimaMm { get; init; } = 100;
    public double DurataMinimaS { get; init; } = 0.15;
    public double SogliaVelocitaMs { get; init; } = 0.05;
    public double FermoFineFaseS { get; init; } = 0.10;
    /// <summary>true: la fase concentrica corrisponde a un aumento della posizione (filo che esce).</summary>
    public bool ConcentricaVersoAlto { get; init; } = true;
    /// <summary>true: ogni ripetizione abbina la concentrica all'eccentrica che la precede (es. squat).</summary>
    public bool IniziaConEccentrica { get; init; } = true;
}

/// <summary>Una fase valida: indici (compresi) nel segnale filtrato.</summary>
public sealed record Fase(VersoFase Verso, int Inizio, int Fine);
