namespace ErgoSpeed.Analysis.Ripetizioni;

/// <summary>
/// Segue i campioni grezzi uno alla volta durante la serie: quanto si sta scendendo adesso (display della profondità) e
/// da quando il filo è fermo (traccia dal vivo). Le misure salvate restano quelle di AnalisiSerie.
/// </summary>
public sealed class InseguitoreMovimento(ParametriRilevamento parametri)
{
    /// <summary>Spostamenti più piccoli sono oscillazioni da fermo: non contano come movimento né come inversione.</summary>
    public const double OscillazioneMm = 30;

    private const double FermoMm = 3;
    private const double FermoS = 0.2;

    private bool _iniziato;
    private bool _scende;
    private double _alto, _basso;       // altezze nel verso della salita
    private double _ancora;             // ultima posizione da cui ci si è mossi davvero
    private double _quotaFerma, _fermoDaS;

    /// <summary>Discesa in corso o, finita quella, l'ultima fatta; null finché nessuna ha raggiunto lo spostamento minimo.</summary>
    public double? DiscesaMm { get; private set; }

    /// <summary>true da quando la discesa supera lo spostamento minimo fino all'inversione.</summary>
    public bool InDiscesa { get; private set; }

    /// <summary>Istante dell'ultimo movimento più grande di OscillazioneMm.</summary>
    public double UltimoMovimentoS { get; private set; }

    public void Aggiungi(Campione c)
    {
        double q = parametri.ConcentricaVersoAlto ? c.PosizioneMm : -c.PosizioneMm;
        if (!_iniziato)
        {
            _iniziato = true;
            _alto = _ancora = _quotaFerma = q;
            _fermoDaS = UltimoMovimentoS = c.TempoS;
            return;
        }

        if (Math.Abs(q - _ancora) >= OscillazioneMm)
        {
            _ancora = q;
            UltimoMovimentoS = c.TempoS;
        }
        if (Math.Abs(q - _quotaFerma) > FermoMm)
        {
            _quotaFerma = q;
            _fermoDaS = c.TempoS;
        }

        if (_scende)
        {
            _basso = Math.Min(_basso, q);
            if (_alto - _basso >= parametri.AmpiezzaMinimaMm)
            {
                DiscesaMm = _alto - _basso;
                InDiscesa = true;
            }
            if (q - _basso >= OscillazioneMm)
            {
                _scende = InDiscesa = false;
                _alto = q;
            }
            return;
        }
        // fermo in alto: la discesa si misura da qui, non dal punto più alto toccato prima di assestarsi
        _alto = c.TempoS - _fermoDaS >= FermoS ? q : Math.Max(_alto, q);
        if (_alto - q >= OscillazioneMm)
        {
            _scende = true;
            _basso = q;
        }
    }
}
