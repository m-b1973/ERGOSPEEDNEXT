namespace ErgoSpeed.Analysis.Ripetizioni;

public enum VersoFase { Concentrica, Eccentrica }

public sealed record ParametriRilevamento
{
    public double AmpiezzaMinimaMm { get; init; } = 100;
    public double DurataMinimaS { get; init; } = 0.15;
    public double SogliaVelocitaMs { get; init; } = 0.05;
    public double FermoFineFaseS { get; init; } = 0.10;
    /// <summary>Una sosta a metà discesa fino a questa durata non divide la discesa in due.</summary>
    public double SostaDiscesaS { get; init; } = 0.5;
    /// <summary>
    /// Dal vivo: tempo senza nuovi campioni dopo il quale il filo si considera fermo. Il sensore consegna i campioni
    /// a gruppi di 8 (8 mm): a 0,05 m/s (soglia di movimento) un gruppo arriva ogni 160 ms. Con 0,16 s un filo che si
    /// muove sopra la soglia non sembra mai fermo, e la ripetizione compare entro 150 ms dalla fine (§3: 200 ms).
    /// </summary>
    public double AttesaCampioneFermoS { get; init; } = 0.16;
    /// <summary>true: la fase concentrica corrisponde a un aumento della posizione (filo che esce).</summary>
    public bool ConcentricaVersoAlto { get; init; } = true;
    /// <summary>true: ogni ripetizione abbina la concentrica all'eccentrica che la precede (es. squat).</summary>
    public bool IniziaConEccentrica { get; init; } = true;
}

/// <summary>Una fase valida: indici (compresi) nel segnale filtrato.</summary>
public sealed record Fase(VersoFase Verso, int Inizio, int Fine);
