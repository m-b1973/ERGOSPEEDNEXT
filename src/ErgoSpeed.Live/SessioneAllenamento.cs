using System.Globalization;
using ErgoSpeed.Analysis.Formati;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Device;
using ErgoSpeed.Device.Diagnostica;

namespace ErgoSpeed.Live;

public sealed record SerieRegistrata(long SerieId, int Numero, StatoSerie Stato, EsitoSerie Esito);

public sealed record ErroreSalvataggio(string Messaggio, string? PercorsoEmergenza);

/// <summary>
/// Le serie di un atleta in una seduta: imposta ogni serie dall'esercizio, la salva alla fine (anche se interrotta dallo
/// scollegamento del sensore) e, se il database non risponde, mette i campioni in un CSV di emergenza. SerieSalvata ed
/// ErroreSalvataggio possono arrivare dal thread del sensore.
/// </summary>
public sealed class SessioneAllenamento
{
    private readonly object _lock = new();
    private readonly HashSet<SerieDalVivo> _salvate = [];
    private readonly Archivio _archivio;
    private readonly ISensore _sensore;
    private readonly string _cartellaEmergenza;
    private readonly Func<DateTime> _adesso;
    private readonly Func<double>? _orologioSerie;
    private readonly ILogDiagnostica _log;
    private Esercizio? _esercizioCorrente;

    public SessioneAllenamento(Archivio archivio, ISensore sensore, Atleta atleta, double massaCorporeaKg,
        string? cartellaEmergenza = null, Func<DateTime>? adesso = null, Func<double>? orologioSerie = null,
        ILogDiagnostica? log = null, TipoSessione tipo = TipoSessione.Allenamento,
        (double MinPercento, double MaxPercento)? zonaObiettivo = null)
    {
        _log = log ?? LogNullo.Istanza;
        Archivio.ValidaMassa(massaCorporeaKg);
        if (zonaObiettivo is { } z) Archivio.ValidaZona(z.MinPercento, z.MaxPercento);
        Tipo = tipo;
        ZonaObiettivoPercento = zonaObiettivo;
        _archivio = archivio;
        _sensore = sensore;
        Atleta = atleta;
        MassaCorporeaKg = massaCorporeaKg;
        _cartellaEmergenza = cartellaEmergenza ?? Path.Combine(Archivio.CartellaPredefinita, "serie-non-salvate");
        _adesso = adesso ?? (() => DateTime.Now);
        _orologioSerie = orologioSerie;
    }

    public Atleta Atleta { get; }
    public double MassaCorporeaKg { get; }

    public TipoSessione Tipo { get; }

    /// <summary>Zona obiettivo in % 1RM; diventa un intervallo di velocità solo con un profilo utilizzabile.</summary>
    public (double MinPercento, double MaxPercento)? ZonaObiettivoPercento { get; }

    /// <summary>Profilo passato alla serie corrente (null: nessun profilo o sessione di profilo).</summary>
    public ProfiloSalvato? ProfiloSerieCorrente { get; private set; }

    private long? _sessioneId;
    private int _serieSalvate;
    private Task _salvataggi = Task.CompletedTask;

    public long? SessioneId
    {
        get { lock (_lock) return _sessioneId; }
    }

    public int SerieSalvate
    {
        get { lock (_lock) return _serieSalvate; }
    }

    /// <summary>Termina quando i salvataggi delle serie interrotte (fatti in background) sono conclusi.</summary>
    public Task AttendiSalvataggiAsync()
    {
        lock (_lock) return _salvataggi;
    }
    public SerieDalVivo? SerieCorrente { get; private set; }

    public event EventHandler<SerieRegistrata>? SerieSalvata;
    public event EventHandler<ErroreSalvataggio>? ErroreSalvataggio;

    /// <summary>Senza obiettivo di profondità il riferimento è la prima ripetizione valida della seduta (vedi SerieDalVivo.Riferimento).</summary>
    public async Task<SerieDalVivo> AvviaSerieAsync(Esercizio esercizio, double caricoKg, Preferenze preferenze,
        double? obiettivoProfonditaMm = null)
    {
        if (SerieCorrente is { InCorso: true }) throw new InvalidOperationException("C'è già una serie in corso.");
        if (!(caricoKg >= 0 && caricoKg <= 1000))
            throw new ArgumentException("Carico non valido: inserire un valore tra 0 e 1000 kg.");

        double soglia = _archivio.SogliaPerdita(Atleta.Id, esercizio, preferenze.SogliaPerdita);
        var parametri = ParametriEsercizio.Da(esercizio, _archivio.LeggiRilevamento());
        // in una sessione di profilo si cercano carichi nuovi: il riferimento è la serie, non il profilo precedente
        var profilo = Tipo == TipoSessione.Profilo ? null : _archivio.UltimoProfilo(Atleta.Id, esercizio.Id);
        (double MinMs, double MaxMs)? zona = null;
        if (ZonaObiettivoPercento is { } z && profilo?.CaricoVelocita is { } cv && cv.Metrica == preferenze.Metrica
            && cv.R2 >= preferenze.R2Minimo)
            zona = cv.IntervalloVelocita(z.MinPercento, z.MaxPercento);
        var profondita = obiettivoProfonditaMm is { } obiettivo ? new RiferimentoProfondita(obiettivo, OrigineRiferimento.Obiettivo)
            : _archivio.PrimaProfonditaDellaSeduta(Atleta.Id, esercizio, _adesso()) is { } prima
                ? new RiferimentoProfondita(prima, OrigineRiferimento.Seduta) : null;
        var impostazioni = new ImpostazioniSerie(parametri, caricoKg,
            caricoKg + esercizio.QuotaMassaCorporea * MassaCorporeaKg, preferenze.Metrica,
            new ImpostazioniPerdita(soglia, R2Minimo: preferenze.R2Minimo), profilo?.CaricoVelocita, zona,
            profondita, preferenze.ToleranzaProfonditaMm);
        long? profiloId = profilo?.Id;

        var serie = new SerieDalVivo(_sensore, impostazioni, _orologioSerie);
        // dal thread del sensore, che tiene il suo lock: il salvataggio (anche 3 s con il database bloccato) va altrove
        serie.Interrotta += (_, esito) =>
        {
            lock (_lock) _salvataggi = _salvataggi.ContinueWith(_ => Salva(serie, esercizio, esito, profiloId), TaskScheduler.Default);
        };
        await serie.AvviaAsync();
        SerieCorrente = serie;
        _esercizioCorrente = esercizio;
        ProfiloSerieCorrente = profilo;
        return serie;
    }

    /// <summary>Ferma e salva la serie corrente; null se il salvataggio non è riuscito (vedi ErroreSalvataggio).</summary>
    public async Task<SerieRegistrata?> FermaSerieAsync()
    {
        var serie = SerieCorrente ?? throw new InvalidOperationException("Nessuna serie in corso.");
        var esito = await serie.FermaAsync();
        return Salva(serie, _esercizioCorrente!, esito, ProfiloSerieCorrente?.Id);
    }

    private SerieRegistrata? Salva(SerieDalVivo serie, Esercizio esercizio, EsitoSerie esito, long? profiloId)
    {
        SerieRegistrata registrata;
        lock (_lock)
        {
            if (!_salvate.Add(serie)) return null;
            try
            {
                // sessione eliminata dallo storico nel frattempo: se ne apre una nuova invece di perdere la serie
                if (_sessioneId is { } esistente && !_archivio.EsisteSessione(esistente))
                {
                    _sessioneId = null;
                    _serieSalvate = 0;
                }
                _sessioneId ??= _archivio.CreaSessione(Atleta.Id, _adesso(), MassaCorporeaKg, Tipo, null,
                    ZonaObiettivoPercento?.MinPercento, ZonaObiettivoPercento?.MaxPercento);
                var imp = serie.Impostazioni;
                string riferimento = esito.Ripetizioni.Any(r => r.Perdita?.Tipo == TipoRiferimento.Profilo) ? "profilo" : "serie";
                long id = _archivio.SalvaSerie(new SerieDaSalvare(_sessioneId.Value, esercizio.Id, imp.CaricoKg, esito.Stato,
                    riferimento, imp.Perdita.Soglia, imp.Metrica, esito.Campioni,
                    esito.Ripetizioni.Select(r => new RipetizioneArchiviata(r.Misure, r.Esclusa, r.Perdita?.Perdita)).ToList(),
                    ProfiloId: riferimento == "profilo" ? profiloId : null, RegistrataIl: _adesso()));
                _serieSalvate++;
                registrata = new SerieRegistrata(id, _serieSalvate, esito.Stato, esito);
            }
            catch (Exception e)
            {
                string? csv = ScriviEmergenza(esito, esercizio, serie.Impostazioni.CaricoKg);
                _log.Scrivi($"Salvataggio della serie non riuscito ({Atleta.NomeCompleto}, {esercizio.Nome}, " +
                            $"{serie.Impostazioni.CaricoKg} kg): {e.Message}. Campioni in: {csv ?? "nessun file (scrittura non riuscita)"}");
                var errore = new ErroreSalvataggio(e.Message, csv);
                ErroreSalvataggio?.Invoke(this, errore);
                return null;
            }
        }
        SerieSalvata?.Invoke(this, registrata);
        return registrata;
    }

    private string? ScriviEmergenza(EsitoSerie esito, Esercizio esercizio, double caricoKg)
    {
        try
        {
            Directory.CreateDirectory(_cartellaEmergenza);
            string file = Path.Combine(_cartellaEmergenza,
                $"serie_{_adesso().ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture)}_{PerNomeFile(Atleta.NomeCompleto)}_" +
                $"{PerNomeFile(esercizio.Nome)}_{caricoKg.ToString("0.#", CultureInfo.InvariantCulture)}kg_{Guid.NewGuid():N}.csv");
            FormatoErgoSpeed.ScriviFileGrezzo(file, esito.Campioni);
            return file;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Testo utilizzabile in un nome di file: spazi e caratteri non validi diventano "_".</summary>
    private static string PerNomeFile(string testo)
    {
        var non = Path.GetInvalidFileNameChars();
        return new string(testo.Trim().Select(c => char.IsWhiteSpace(c) || non.Contains(c) ? '_' : c).ToArray());
    }
}
