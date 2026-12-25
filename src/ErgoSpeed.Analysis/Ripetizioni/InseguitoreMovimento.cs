namespace ErgoSpeed.Analysis.Ripetizioni;

/// <summary>
/// Segue i campioni grezzi uno alla volta durante la serie: posizione rispetto allo zero, punto più lontano raggiunto
/// (display della profondità) e da quando il filo è fermo (traccia dal vivo). Le misure salvate restano quelle di
/// AnalisiSerie.
/// </summary>
public sealed class InseguitoreMovimento(ParametriRilevamento parametri)
{
    /// <summary>Spostamenti più piccoli sono oscillazioni da fermo: non contano come movimento né come inversione.</summary>
    public const double OscillazioneMm = 30;

    private const double FermoMm = 5;
    private const double FermoS = 0.5;

    // verso in cui ci si allontana dalla partenza: in basso nello squat (prima la discesa), in alto nello stacco
    private readonly int _verso = VersoPartenza(parametri);

    private bool _iniziato;
    private bool _siAllontana;
    private double _vicino, _lontano;   // estremi del movimento attuale, nel verso di allontanamento
    private double _ancora;             // ultima posizione da cui ci si è mossi davvero
    private double _ultima;
    private double _quotaFerma, _fermoDaS;
    private bool _assestato;            // sosta già riconosciuta: lo zero è fissato lì
    private bool _zeroScelto;           // zero fissato con Azzera: non si sposta più da solo

    /// <summary>−1 se la ripetizione comincia riducendo la posizione (come lo squat), +1 se aumentandola.</summary>
    public static int VersoPartenza(ParametriRilevamento p) => p.IniziaConEccentrica == p.ConcentricaVersoAlto ? -1 : 1;

    /// <summary>
    /// Posizione che vale 0: il punto da cui comincia la prima ripetizione (nello squat l'ultima sosta in piedi, anche se
    /// la serie è stata avviata prima di alzarsi), oppure quella scelta con Azzera.
    /// </summary>
    public double ZeroMm { get; private set; }

    /// <summary>Posizione attuale rispetto allo zero, negativa sotto; null senza campioni.</summary>
    public double? PosizioneMm => _iniziato ? _ultima - ZeroMm : null;

    /// <summary>
    /// Punto più lontano dallo zero nella ripetizione in corso o, finita quella, nell'ultima; null finché nessuna ha
    /// raggiunto lo spostamento minimo di una fase.
    /// </summary>
    public double? EstremoMm { get; private set; }

    /// <summary>true finché EstremoMm può ancora crescere: diventa false appena si torna indietro di OscillazioneMm.</summary>
    public bool EstremoInCorso { get; private set; }

    /// <summary>Istante dell'ultimo movimento più grande di OscillazioneMm.</summary>
    public double UltimoMovimentoS { get; private set; }

    /// <summary>La posizione attuale diventa lo zero; il punto più lontano riparte da capo.</summary>
    public void Azzera()
    {
        _zeroScelto = true;
        PartiDaQui();
    }

    /// <summary>Corregge lo zero trovato da solo quando si scopre dove comincia la prima ripetizione; non tocca quello scelto.</summary>
    public void CorreggiZero(double posizioneMm)
    {
        if (_zeroScelto) return;
        EstremoMm += ZeroMm - posizioneMm;
        ZeroMm = posizioneMm;
    }

    private void PartiDaQui()
    {
        ZeroMm = _ultima;
        EstremoMm = null;
        EstremoInCorso = false;
        _siAllontana = false;
        _vicino = _verso * _ultima;
    }

    public void Aggiungi(Campione c)
    {
        _ultima = c.PosizioneMm;
        if (!_iniziato)
        {
            _iniziato = true;
            _ancora = _quotaFerma = _ultima;
            UltimoMovimentoS = _fermoDaS = c.TempoS;
            PartiDaQui();
            return;
        }
        if (Math.Abs(_ultima - _ancora) >= OscillazioneMm)
        {
            _ancora = _ultima;
            UltimoMovimentoS = c.TempoS;
        }

        if (Math.Abs(_ultima - _quotaFerma) > FermoMm)
        {
            _quotaFerma = _ultima;
            _fermoDaS = c.TempoS;
            _assestato = false;
        }
        bool zeroDaTrovare = !_zeroScelto && EstremoMm is null;
        if (zeroDaTrovare && !_assestato && c.TempoS - _fermoDaS >= FermoS)
        {
            _assestato = true;
            PartiDaQui();
        }

        double x = _verso * _ultima;
        if (!_siAllontana)
        {
            _vicino = Math.Min(_vicino, x);
            if (x - _vicino < OscillazioneMm) return;
            _siAllontana = true;
            _lontano = x;
        }
        _lontano = Math.Max(_lontano, x);
        if (zeroDaTrovare && _lontano - _vicino >= parametri.AmpiezzaFaseMm) ZeroMm = _verso * _vicino;
        // l'atterraggio di un salto torna alla partenza senza superarla: non è una nuova discesa
        if (_lontano - _vicino >= parametri.AmpiezzaFaseMm && _lontano - _verso * ZeroMm >= parametri.AmpiezzaFaseMm)
        {
            EstremoMm = _verso * _lontano - ZeroMm;
            EstremoInCorso = true;
        }
        if (_lontano - x >= OscillazioneMm)
        {
            _siAllontana = false;
            EstremoInCorso = false;
            _vicino = x;
        }
    }
}
