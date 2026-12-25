namespace ErgoSpeed.Analysis.Video;

/// <summary>Lo stesso istante nel video e nella serie, in secondi.</summary>
public readonly record struct PuntoSincronia(double VideoS, double SerieS);

/// <summary>
/// Collega il tempo del video a quello della serie. Con un punto il video è a velocità normale; il secondo serve per i video
/// già salvati al rallentatore, e dà il rapporto tra i due tempi.
/// </summary>
public sealed record SincroniaVideo(PuntoSincronia Primo, PuntoSincronia? Secondo = null)
{
    /// <summary>Più vicini di così, un fotogramma di errore falserebbe il rapporto.</summary>
    public const double DistanzaMinimaS = 1;

    /// <summary>Secondi di video per ogni secondo vero: 1 = normale, 8 = rallentato otto volte.</summary>
    public double Rapporto => Secondo is { } s ? (s.VideoS - Primo.VideoS) / (s.SerieS - Primo.SerieS) : 1;

    public double SerieS(double videoS) => Primo.SerieS + (videoS - Primo.VideoS) / Rapporto;
    public double VideoS(double serieS) => Primo.VideoS + (serieS - Primo.SerieS) * Rapporto;

    /// <summary>Lo stesso istante della serie cade più avanti (o più indietro) nel video.</summary>
    public SincroniaVideo Sposta(double videoS) => new(Primo with { VideoS = Primo.VideoS + videoS },
        Secondo is { } s ? s with { VideoS = s.VideoS + videoS } : null);

    /// <summary>Perché il secondo punto non va bene; null = va bene.</summary>
    public static string? Problema(PuntoSincronia primo, PuntoSincronia secondo)
    {
        double serie = secondo.SerieS - primo.SerieS, video = secondo.VideoS - primo.VideoS;
        if (Math.Abs(serie) < DistanzaMinimaS)
            return "Il secondo punto è troppo vicino al primo: scegli una ripetizione più lontana, meglio l'ultima.";
        return video / serie <= 0
            ? "Nel video il secondo punto non segue l'ordine delle ripetizioni: controlla la ripetizione scelta e il momento in cui hai fermato il video."
            : null;
    }
}

/// <summary>Numero e istante dei fotogrammi di un video.</summary>
public readonly record struct Fotogrammi(double AlSecondo)
{
    /// <summary>Il fotogramma mostrato a quell'istante, da 0.</summary>
    public int Indice(double tempoS) => Math.Max(0, (int)Math.Floor(tempoS * AlSecondo + 1e-3));
    public double Inizio(int indice) => indice / AlSecondo;
    /// <summary>Dove fermare il lettore per vedere quel fotogramma: sul bordo potrebbe mostrare quello accanto.</summary>
    public double Centro(int indice) => (indice + 0.5) / AlSecondo;
}
