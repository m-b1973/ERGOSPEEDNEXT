namespace ErgoSpeed.Analysis.Video;

/// <summary>
/// Il tempo del video durante la riproduzione, ricavato dal tempo dello schermo. Se un fotogramma non è ancora pronto aspetta,
/// invece di andare avanti da solo: così il cursore dei grafici non si stacca mai dall'immagine.
/// </summary>
public sealed class OrologioVideo
{
    /// <summary>Oltre questa pausa dello schermo il video riprende da dov'era, senza saltare in avanti.</summary>
    public const double PausaMassimaS = 0.1;

    private double _videoS;
    private double? _schermoS;

    public double Velocita { get; set; } = 1;

    /// <summary>Riparte da questo istante del video al prossimo aggiornamento dello schermo.</summary>
    public void Parti(double videoS) => (_videoS, _schermoS) = (videoS, null);

    /// <summary>L'istante del video da mostrare a quell'istante dello schermo.</summary>
    public double Avanza(double schermoS)
    {
        if (_schermoS is { } prima && schermoS - prima is > 0 and <= PausaMassimaS) _videoS += (schermoS - prima) * Velocita;
        _schermoS = schermoS;
        return _videoS;
    }

    /// <summary>Il decodificatore è rimasto indietro: il tempo si ferma sul fotogramma mostrato.</summary>
    public void Aspetta(double mostratoS) => _videoS = Math.Min(_videoS, mostratoS);
}

/// <summary>Quali fotogrammi preparare in riproduzione: di un video a 240 al secondo lo schermo ne mostra uno su quattro.</summary>
public sealed class SceltaFotogrammi(double velocita, double alSecondoSchermo = 60)
{
    private double _prossimoS = double.NegativeInfinity;

    public bool Serve(double tempoS)
    {
        if (tempoS < _prossimoS - 1e-4) return false;
        double passo = velocita / alSecondoSchermo;
        _prossimoS = double.IsInfinity(_prossimoS) ? tempoS + passo : Math.Max(_prossimoS + passo, tempoS);
        return true;
    }
}
