using System.Diagnostics;
using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.Data;
using ErgoSpeed.Device;

namespace ErgoSpeed.Live;

public sealed record ImpostazioniSerie(ParametriRilevamento Parametri, double CaricoKg, double MassaSistemaKg,
    MetricaPrincipale Metrica, ImpostazioniPerdita Perdita, ProfiloCaricoVelocita? Profilo = null,
    (double MinMs, double MaxMs)? ZonaObiettivo = null, RiferimentoProfondita? Profondita = null, double TolleranzaProfonditaMm = 25);

/// <summary>Una ripetizione durante la serie: Perdita null se esclusa.</summary>
public sealed record RipetizioneDalVivo(Ripetizione Misure, bool Esclusa, EsitoPerdita? Perdita)
{
    public int Numero => Misure.Numero;

    /// <summary>Profondità meno quella di riferimento; null se esclusa o senza riferimento.</summary>
    public double? ScostamentoMm { get; init; }

    /// <summary>true se lo scostamento supera la tolleranza: la ripetizione conta lo stesso, ma si segnala.</summary>
    public bool FuoriProfondita { get; init; }
}

public sealed record EsitoSerie(StatoSerie Stato, IReadOnlyList<Campione> Campioni,
    IReadOnlyList<RipetizioneDalVivo> Ripetizioni);

/// <summary>
/// Posizione rispetto allo zero (negativa sotto) e punto più lontano della ripetizione in corso o dell'ultima; null
/// finché non ci sono. InCorso: non si è ancora tornati indietro, quindi il punto più lontano può ancora crescere.
/// </summary>
public readonly record struct StatoPosizione(double? Mm, double? EstremoMm, bool InCorso = false);

/// <summary>Punti da disegnare; Ferma: il tempo non scorre e si vede tutta la serie fin qui.</summary>
public sealed record TracciaMostrata(IReadOnlyList<PuntoTraccia> Punti, bool Ferma);

/// <summary>
/// Una serie in corso: raccoglie i campioni del sensore, ricalcola ripetizioni e perdita di velocità quando si chiama
/// Aggiorna e si chiude con FermaAsync, oppure da sola se il sensore si scollega. RipetizioniAggiornate e
/// NuovaRipetizione arrivano dal thread che chiama Aggiorna, Escludi o AnnullaUltima; Interrotta dal thread del sensore.
/// </summary>
public sealed class SerieDalVivo(ISensore sensore, ImpostazioniSerie impostazioni, Func<double>? orologio = null)
{
    /// <summary>Tempo senza movimento dopo il quale la traccia si ferma e mostra tutta la serie.</summary>
    public const double PausaS = 2;
    private const double AttesaMassimaS = 10;

    private readonly object _lock = new();
    private readonly List<Campione> _campioni = [];
    private readonly HashSet<int> _escluse = [];
    private readonly Stopwatch _cronometro = new();
    private readonly InseguitoreMovimento _movimento = new(impostazioni.Parametri);
    private IReadOnlyList<Ripetizione> _misure = [];
    private IReadOnlyList<(double InizioS, double FineS)> _saliteIniziali = [];
    private IReadOnlyList<(double InizioS, double FineS)> _atterraggi = [];
    private IReadOnlyList<(double InizioS, double FineS)> _sottoMinimo = [];
    private IReadOnlyList<RipetizioneDalVivo> _ripetizioni = [];
    private RiferimentoProfondita? _riferimento = impostazioni.Profondita;
    private bool _inCorso;
    private bool _partita;
    private bool _avviata;
    private EsitoSerie? _esito;

    public ImpostazioniSerie Impostazioni => impostazioni;

    /// <summary>
    /// Profondità di riferimento: l'obiettivo o la prima ripetizione della seduta; nella prima serie la prima ripetizione non
    /// esclusa di questa. null finché non c'è.
    /// </summary>
    public RiferimentoProfondita? Riferimento
    {
        get { lock (_lock) return _riferimento; }
    }

    public bool InCorso
    {
        get { lock (_lock) return _inCorso; }
    }

    public IReadOnlyList<RipetizioneDalVivo> Ripetizioni
    {
        get { lock (_lock) return _ripetizioni; }
    }

    /// <summary>Salite prima della prima ripetizione (alzarsi, raggiungere la sbarra): non contano in nessuna misura.</summary>
    public IReadOnlyList<(double InizioS, double FineS)> SaliteIniziali
    {
        get { lock (_lock) return _saliteIniziali; }
    }

    /// <summary>Atterraggi ammortizzati dopo un salto: non sono ripetizioni e non contano in nessuna misura.</summary>
    public IReadOnlyList<(double InizioS, double FineS)> Atterraggi
    {
        get { lock (_lock) return _atterraggi; }
    }

    /// <summary>Ripetizioni più corte dello spostamento minimo dell'esercizio: non contano in nessuna misura.</summary>
    public IReadOnlyList<(double InizioS, double FineS)> SottoMinimo
    {
        get { lock (_lock) return _sottoMinimo; }
    }

    /// <summary>
    /// true negli esercizi che iniziano in salita finché la prima ripetizione non è tornata giù: potrebbe essere la salita
    /// per mettersi in posizione, e in quel caso sparirà.
    /// </summary>
    public bool PrimaProvvisoria
    {
        get { lock (_lock) return _inCorso && !impostazioni.Parametri.IniziaConEccentrica && _misure is [{ Eccentrica: null }]; }
    }

    public event EventHandler<IReadOnlyList<RipetizioneDalVivo>>? RipetizioniAggiornate;
    public event EventHandler<RipetizioneDalVivo>? NuovaRipetizione;
    public event EventHandler<EsitoSerie>? Interrotta;

    public async Task AvviaAsync()
    {
        lock (_lock)
        {
            if (_avviata) throw new InvalidOperationException("La serie è già stata avviata.");
            _avviata = true;
            _inCorso = true;
        }
        sensore.CampioniRicevuti += AlCampioni;
        sensore.StatoCambiato += AlCambioStato;
        try
        {
            await sensore.AvviaAsync();
        }
        catch
        {
            Stacca();
            lock (_lock) _inCorso = false;
            throw;
        }
        lock (_lock) _partita = true;
        _cronometro.Start();
    }

    /// <summary>Ricalcola le ripetizioni con i campioni arrivati fin qui (da chiamare ogni 50 ms durante la serie).</summary>
    public void Aggiorna()
    {
        IReadOnlyList<RipetizioneDalVivo> tutte;
        List<RipetizioneDalVivo> nuove;
        lock (_lock)
        {
            if (!_inCorso || _campioni.Count == 0) return;
            double adesso = Math.Max(orologio?.Invoke() ?? _cronometro.Elapsed.TotalSeconds, _campioni[^1].TempoS);
            var analisi = AnalisiSerie.AnalizzaTutto(_campioni, impostazioni.Parametri, impostazioni.MassaSistemaKg, adesso);
            var misure = analisi.Ripetizioni;
            // la prima "ripetizione" era la salita per mettersi in posizione (trazioni): al suo posto c'è quella vera
            bool sostituita = misure.Count > 0 && _misure.Count > 0
                && misure[0].Concentrica.InizioS > _misure[0].Concentrica.InizioS + _misure[0].Concentrica.DurataS;
            bool altraSalita = analisi.SaliteIniziali.Count != _saliteIniziali.Count || analisi.SottoMinimo.Count != _sottoMinimo.Count;
            _saliteIniziali = analisi.SaliteIniziali;
            _atterraggi = analisi.Atterraggi;
            _sottoMinimo = analisi.SottoMinimo;
            // stesso numero di ripetizioni: si notifica solo se l'ultima ha appena chiuso la discesa (esercizi che
            // iniziano in concentrica), senza segnalarla di nuovo come ripetizione nuova
            if (!sostituita && !altraSalita && misure.Count == _misure.Count
                && (misure.Count == 0 || (misure[^1].Eccentrica is null) == (_misure[^1].Eccentrica is null))) return;
            int primaNuova = sostituita ? misure.Count - 1 : Math.Min(_misure.Count, misure.Count);
            if (sostituita)
            {
                // un'esclusione fatta finora riguardava quella salita, non la prima ripetizione vera
                _escluse.Clear();
                double inizio = misure[0].Concentrica.InizioS;
                _movimento.CorreggiZero(_campioni.FindLast(c => c.TempoS <= inizio).PosizioneMm);
            }
            _misure = misure;
            _ripetizioni = Valuta(misure);
            tutte = _ripetizioni;
            nuove = _ripetizioni.Skip(primaNuova).ToList();
        }
        RipetizioniAggiornate?.Invoke(this, tutte);
        foreach (var r in nuove) NuovaRipetizione?.Invoke(this, r);
    }

    public async Task<EsitoSerie> FermaAsync()
    {
        lock (_lock)
        {
            if (!_inCorso) throw new InvalidOperationException("La serie non è in corso.");
        }
        await sensore.FermaAsync();
        var esito = Concludi(StatoSerie.Completa, out _);
        RipetizioniAggiornate?.Invoke(this, esito.Ripetizioni);
        return esito;
    }

    public void Escludi(int numero, bool esclusa)
    {
        IReadOnlyList<RipetizioneDalVivo> tutte;
        lock (_lock)
        {
            bool cambiata = esclusa ? _escluse.Add(numero) : _escluse.Remove(numero);
            if (!cambiata) return;
            _ripetizioni = Valuta(_misure);
            tutte = _ripetizioni;
        }
        RipetizioniAggiornate?.Invoke(this, tutte);
    }

    /// <summary>Esclude l'ultima ripetizione non ancora esclusa; false se non ce ne sono.</summary>
    public bool AnnullaUltima()
    {
        int? numero;
        lock (_lock) numero = _ripetizioni.LastOrDefault(r => !r.Esclusa)?.Numero;
        if (numero is not { } n) return false;
        Escludi(n, true);
        return true;
    }

    /// <summary>Posizione e velocità dal vivo (§6) degli ultimi secondi di campioni.</summary>
    public IReadOnlyList<PuntoTraccia> Traccia(double ultimiSecondi)
    {
        List<Campione> finestra;
        lock (_lock)
        {
            if (_campioni.Count == 0) return [];
            double da = _campioni[^1].TempoS - ultimiSecondi;
            int prima = _campioni.FindLastIndex(c => c.TempoS < da) + 1;
            finestra = _campioni.GetRange(prima, _campioni.Count - prima);
        }
        return VelocitaDalVivo.Calcola(finestra);
    }

    /// <summary>Posizione dal vivo, per il display. Lo zero è la posizione all'avvio della serie.</summary>
    public StatoPosizione Posizione
    {
        get { lock (_lock) return new StatoPosizione(_movimento.PosizioneMm, _movimento.EstremoMm, _movimento.EstremoInCorso); }
    }

    /// <summary>Posizione del sensore che vale 0 nel display e nella traccia.</summary>
    public double ZeroMm
    {
        get { lock (_lock) return _movimento.ZeroMm; }
    }

    /// <summary>La posizione attuale diventa lo zero. Le misure non cambiano.</summary>
    public void AzzeraPosizione()
    {
        lock (_lock) _movimento.Azzera();
    }

    /// <summary>true dopo più di PausaS senza movimento, se c'è almeno una ripetizione da mostrare.</summary>
    public bool InPausa
    {
        get
        {
            lock (_lock)
                return _misure.Count > 0 && _campioni.Count > 0 && _campioni[^1].TempoS - _movimento.UltimoMovimentoS > PausaS;
        }
    }

    /// <summary>
    /// Come Traccia, ma in pausa mostra tutta la serie fin qui; i campioni si continuano a raccogliere e al movimento
    /// successivo la traccia torna a scorrere.
    /// </summary>
    public TracciaMostrata TracciaConPausa(double ultimiSecondi) =>
        InPausa ? new TracciaMostrata(TracciaIntera(), true) : new TracciaMostrata(Traccia(ultimiSecondi), false);

    /// <summary>Tutta la serie, dalla prima ripetizione all'ultimo movimento: senza le attese all'inizio e alla fine.</summary>
    public IReadOnlyList<PuntoTraccia> TracciaIntera()
    {
        List<Campione> finestra;
        lock (_lock)
        {
            if (_campioni.Count == 0 || IntervalloRipetizione.DellaSerie(_misure, _movimento.UltimoMovimentoS) is not { } intervallo)
                return Traccia(double.MaxValue);
            var (inizio, fine) = intervallo;
            // anche le salite iniziali, se non c'è in mezzo una lunga attesa
            for (int i = _saliteIniziali.Count - 1; i >= 0 && inizio - _saliteIniziali[i].FineS <= AttesaMassimaS; i--)
                inizio = _saliteIniziali[i].InizioS - 0.5;
            int prima = _campioni.FindLastIndex(c => c.TempoS < inizio) + 1;
            int dopo = _campioni.FindIndex(prima, c => c.TempoS > fine);
            finestra = _campioni.GetRange(prima, (dopo < 0 ? _campioni.Count : dopo) - prima);
        }
        return VelocitaDalVivo.Calcola(finestra);
    }

    private void AlCampioni(object? mittente, IReadOnlyList<Campione> lotto)
    {
        lock (_lock)
        {
            if (!_inCorso) return;
            _campioni.AddRange(lotto);
            foreach (var c in lotto) _movimento.Aggiungi(c);
        }
    }

    private void AlCambioStato(object? mittente, StatoSensore stato)
    {
        if (stato != StatoSensore.NonCollegato) return;
        lock (_lock)
        {
            // uno scollegamento durante l'avvio lo segnala già AvviaAsync con un errore: niente serie interrotta vuota
            if (!_inCorso || !_partita) return;
        }
        var esito = Concludi(StatoSerie.Interrotta, out bool primaVolta);
        if (!primaVolta) return;
        RipetizioniAggiornate?.Invoke(this, esito.Ripetizioni);
        Interrotta?.Invoke(this, esito);
    }

    private EsitoSerie Concludi(StatoSerie stato, out bool primaVolta)
    {
        Stacca();
        lock (_lock)
        {
            if (_esito is not null)
            {
                primaVolta = false;
                return _esito;
            }
            _inCorso = false;
            var campioni = _campioni.ToList();
            (_misure, _saliteIniziali, _atterraggi, _sottoMinimo) = AnalisiSerie.AnalizzaTutto(campioni, impostazioni.Parametri, impostazioni.MassaSistemaKg);
            _ripetizioni = Valuta(_misure);
            _esito = new EsitoSerie(stato, campioni, _ripetizioni);
            primaVolta = true;
            return _esito;
        }
    }

    private IReadOnlyList<RipetizioneDalVivo> Valuta(IReadOnlyList<Ripetizione> misure)
    {
        var valutate = ValutazionePerdita.Valuta(misure, _escluse, impostazioni);
        double Profondita(RipetizioneDalVivo r) => RiferimentoProfondita.Misura(r.Misure, impostazioni.Parametri.IniziaConEccentrica);
        // la salita provvisoria potrebbe essere quella per mettersi in posizione: non fa da riferimento
        bool provvisoria = _inCorso && !impostazioni.Parametri.IniziaConEccentrica && misure is [{ Eccentrica: null }];
        _riferimento = impostazioni.Profondita
            ?? (!provvisoria && valutate.FirstOrDefault(r => !r.Esclusa && double.IsFinite(Profondita(r))) is { } prima
                ? new RiferimentoProfondita(Profondita(prima), OrigineRiferimento.Serie) : null);
        if (_riferimento is not { } riferimento || provvisoria) return valutate;
        return valutate.Select(r => r.Esclusa || !double.IsFinite(Profondita(r)) ? r : r with
        {
            ScostamentoMm = Profondita(r) - riferimento.Mm,
            FuoriProfondita = riferimento.Stato(Profondita(r), impostazioni.TolleranzaProfonditaMm) != StatoProfondita.Raggiunta,
        }).ToList();
    }

    private void Stacca()
    {
        sensore.CampioniRicevuti -= AlCampioni;
        sensore.StatoCambiato -= AlCambioStato;
    }
}
