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
    (double MinMs, double MaxMs)? ZonaObiettivo = null);

/// <summary>Una ripetizione durante la serie: Perdita null se esclusa.</summary>
public sealed record RipetizioneDalVivo(Ripetizione Misure, bool Esclusa, EsitoPerdita? Perdita)
{
    public int Numero => Misure.Numero;
}

public sealed record EsitoSerie(StatoSerie Stato, IReadOnlyList<Campione> Campioni,
    IReadOnlyList<RipetizioneDalVivo> Ripetizioni);

/// <summary>
/// Una serie in corso: raccoglie i campioni del sensore, ricalcola ripetizioni e perdita di velocità quando si chiama
/// Aggiorna e si chiude con FermaAsync, oppure da sola se il sensore si scollega. RipetizioniAggiornate e
/// NuovaRipetizione arrivano dal thread che chiama Aggiorna, Escludi o AnnullaUltima; Interrotta dal thread del sensore.
/// </summary>
public sealed class SerieDalVivo(ISensore sensore, ImpostazioniSerie impostazioni, Func<double>? orologio = null)
{
    private readonly object _lock = new();
    private readonly List<Campione> _campioni = [];
    private readonly HashSet<int> _escluse = [];
    private readonly Stopwatch _cronometro = new();
    private IReadOnlyList<Ripetizione> _misure = [];
    private IReadOnlyList<RipetizioneDalVivo> _ripetizioni = [];
    private bool _inCorso;
    private bool _avviata;
    private EsitoSerie? _esito;

    public ImpostazioniSerie Impostazioni => impostazioni;

    public bool InCorso
    {
        get { lock (_lock) return _inCorso; }
    }

    public IReadOnlyList<RipetizioneDalVivo> Ripetizioni
    {
        get { lock (_lock) return _ripetizioni; }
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
            var misure = AnalisiSerie.Analizza(_campioni, impostazioni.Parametri, impostazioni.MassaSistemaKg, adesso);
            if (misure.Count == _misure.Count) return;
            int primaNuova = Math.Min(_misure.Count, misure.Count);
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

    private void AlCampioni(object? mittente, IReadOnlyList<Campione> lotto)
    {
        lock (_lock)
        {
            if (_inCorso) _campioni.AddRange(lotto);
        }
    }

    private void AlCambioStato(object? mittente, StatoSensore stato)
    {
        if (stato != StatoSensore.NonCollegato || !InCorso) return;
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
            _misure = AnalisiSerie.Analizza(campioni, impostazioni.Parametri, impostazioni.MassaSistemaKg);
            _ripetizioni = Valuta(_misure);
            _esito = new EsitoSerie(stato, campioni, _ripetizioni);
            primaVolta = true;
            return _esito;
        }
    }

    private IReadOnlyList<RipetizioneDalVivo> Valuta(IReadOnlyList<Ripetizione> misure)
    {
        var valori = new List<double>();
        var risultato = new List<RipetizioneDalVivo>(misure.Count);
        foreach (var m in misure)
        {
            if (_escluse.Contains(m.Numero))
            {
                risultato.Add(new RipetizioneDalVivo(m, true, null));
                continue;
            }
            valori.Add(m.Valore(impostazioni.Metrica));
            var perdita = PerditaVelocita.Valuta(valori, impostazioni.Profilo, impostazioni.CaricoKg, impostazioni.Metrica,
                impostazioni.Perdita, impostazioni.ZonaObiettivo);
            risultato.Add(new RipetizioneDalVivo(m, false, perdita));
        }
        return risultato;
    }

    private void Stacca()
    {
        sensore.CampioniRicevuti -= AlCampioni;
        sensore.StatoCambiato -= AlCambioStato;
    }
}
