using System.Collections.ObjectModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.Data;
using ErgoSpeed.Reports;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.App.ViewModels;

/// <summary>Una curva di velocità che si può accendere o spegnere.</summary>
public sealed partial class FiltroAnalisi(TipoFiltro tipo, string nome, string breve, string colore, CurvaVelocita curva,
    IReadOnlyList<PiccoSalita> picchi) : ObservableObject
{
    public TipoFiltro Tipo => tipo;
    public string Nome => nome;
    public string Breve => breve;
    public string Colore => colore;
    public CurvaVelocita Curva => curva;
    public IReadOnlyList<PiccoSalita> Picchi => picchi;
    [ObservableProperty] private bool _visibile;
}

/// <summary>Un punto chiave nella tabella: il numero è lo stesso scritto sul grafico.</summary>
public sealed partial class RigaPunto(int numero, PuntoChiave punto, double origineS, bool visibile) : ObservableObject
{
    public int Numero => numero;
    public PuntoChiave Punto => punto;
    public double X => punto.TempoS - origineS;
    public string Nome => punto.Nome;
    public string Tempo => Formato.Num(X, "0.000");
    public string Posizione => Formato.Num(punto.PosizioneMm, "0");
    public string Velocita => Formato.Num(punto.VelocitaMs, "0.00");
    [ObservableProperty] private bool _visibile = visibile;
}

/// <summary>Una misura: a 10 Hz è quella salvata; gli altri filtri solo per il picco di velocità, che cambia davvero.</summary>
public sealed record RigaMisura(string Nome, string Hz10, string Media5, string Grezzo, string Spiegazione);

/// <summary>Studio di una ripetizione alla volta: i tre filtri sovrapposti, i punti chiave e le misure scelte. Non salva misure.</summary>
public sealed partial class AnalisiRipetizioneViewModel : ObservableObject
{
    private const string ChiaveFiltri = "Analisi.Filtri";
    private const string ChiavePunti = "Analisi.PuntiNascosti";
    private const string ChiaveIniziale = "posizione_iniziale";

    /// <summary>Misure di partenza: prima quelle che cambiano con il filtro.</summary>
    private static readonly string[] MisurePredefinite =
    [
        "v_picco", "tempo_picco_v", "mpv", "v_media", "percentuale_propulsiva", "da_iniziale_ecc", "ampiezza", "oltre_iniziale",
        "durata", "durata_ecc", "v_media_ecc", "pausa", "potenza_media_spinta", "perdita",
    ];

    private readonly Servizi _servizi;
    private readonly SerieSalvata _serie;
    private readonly bool _versoAlto;
    private readonly HashSet<string> _nascosti;

    /// <summary>L'indice, da 0, della ripetizione mostrata.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PrecedenteCommand), nameof(SuccessivaCommand))]
    private int _indice = -1;

    [ObservableProperty] private bool _mostraIniziale;
    [ObservableProperty] private string _messaggio = "";

    public AnalisiRipetizioneViewModel(Servizi servizi, string titolo, SerieSalvata serie, Esercizio esercizio,
        IReadOnlyList<RigaRipetizioneStorico> ripetizioni, int indice)
    {
        _servizi = servizi;
        _serie = serie;
        _versoAlto = esercizio.ConcentricaVersoAlto;
        Titolo = titolo;
        Ripetizioni = ripetizioni;
        Segnale = ElaborazioneSegnale.Elabora(serie.Campioni);

        var misure = ripetizioni.Select(r => r.Misure).ToList();
        var scelti = Leggi(ChiaveFiltri)?.Split(';');
        foreach (var (tipo, nome, breve, colore) in new[]
                 {
                     (TipoFiltro.Hz10, "10 Hz (misure)", "10 Hz", "#2D9CDB"),
                     (TipoFiltro.Media5mm, "Media 5 mm", "5 mm", "#F2994A"),
                     (TipoFiltro.Grezzo, "Senza filtro", "grezzo", "#9AA0A6"),
                 })
        {
            var curva = tipo == TipoFiltro.Hz10
                ? new CurvaVelocita(Enumerable.Range(0, Segnale.Lunghezza).Select(Segnale.Tempo).ToArray(), Segnale.VelocitaMs)
                : ConfrontoFiltri.Velocita(serie.Campioni, tipo);
            var f = new FiltroAnalisi(tipo, nome, breve, colore, curva, ConfrontoFiltri.Picchi(curva, misure))
            {
                Visibile = scelti?.Contains(tipo.ToString()) ?? true,
            };
            f.PropertyChanged += (_, _) =>
            {
                Salva(ChiaveFiltri, string.Join(';', Filtri.Where(x => x.Visibile).Select(x => x.Tipo)));
                OnPropertyChanged(nameof(ConMedia5));
                OnPropertyChanged(nameof(ConGrezzo));
                Cambiato?.Invoke(this, EventArgs.Empty);
            };
            Filtri.Add(f);
        }

        _nascosti = (Leggi(ChiavePunti) ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        _mostraIniziale = !_nascosti.Contains(ChiaveIniziale);
        Misure = new SceltaColonne("Analisi.Misure", Leggi, Salva, MisurePredefinite);
        Misure.Cambiate += (_, _) => RiempiMisure();
        Indice = Math.Clamp(indice, 0, ripetizioni.Count - 1);
    }

    public string Titolo { get; }
    public IReadOnlyList<RigaRipetizioneStorico> Ripetizioni { get; }
    public SegnaleFiltrato Segnale { get; }
    public List<FiltroAnalisi> Filtri { get; } = [];
    public bool ConMedia5 => Filtri.Any(f => f is { Tipo: TipoFiltro.Media5mm, Visibile: true });
    public bool ConGrezzo => Filtri.Any(f => f is { Tipo: TipoFiltro.Grezzo, Visibile: true });

    /// <summary>Le voci del menu per saltare a una ripetizione.</summary>
    public IReadOnlyList<string> Voci => Ripetizioni.Select(r => $"Ripetizione {r.Numero} di {Ripetizioni.Count}").ToList();

    public ObservableCollection<RigaPunto> Punti { get; } = [];
    public ObservableCollection<RigaMisura> RigheMisure { get; } = [];

    /// <summary>Quali misure mostrare in tabella e in che ordine, ricordate a parte da Storico e Allenamento.</summary>
    public SceltaColonne Misure { get; }

    /// <summary>I tempi mostrati partono dall'inizio della ripetizione.</summary>
    public double OrigineS { get; private set; }

    public double PosizioneInizialeMm { get; private set; }
    public bool HaIniziale => double.IsFinite(PosizioneInizialeMm);

    /// <summary>Dall'inizio della ripetizione al suo punto più alto, nei tempi mostrati.</summary>
    public double DurataS { get; private set; }

    /// <summary>Cambiata la ripetizione: i grafici la inquadrano da capo.</summary>
    public event EventHandler? RipetizioneCambiata;

    /// <summary>Cambiati filtri o punti: i grafici si ridisegnano senza perdere l'ingrandimento.</summary>
    public event EventHandler? Cambiato;

    partial void OnIndiceChanged(int value)
    {
        // il menu, mentre si svuota, passa da −1
        if (value < 0 || value >= Ripetizioni.Count) return;
        var r = Ripetizioni[value].Misure;
        var (inizio, fine) = IntervalloRipetizione.Di(r);
        OrigineS = inizio;
        PosizioneInizialeMm = PuntiChiave.PosizioneInizialeMm(Segnale, r, _versoAlto);
        Punti.Clear();
        foreach (var p in PuntiChiave.Di(Segnale, r, _versoAlto))
        {
            var riga = new RigaPunto(Punti.Count + 1, p, inizio, !_nascosti.Contains(p.Tipo.ToString()));
            riga.PropertyChanged += (_, _) => Nascondi(p.Tipo.ToString(), !riga.Visibile);
            Punti.Add(riga);
        }
        DurataS = Math.Max(fine - inizio, Punti.Count > 0 ? Punti[^1].X : 0);
        OnPropertyChanged(nameof(HaIniziale));
        RiempiMisure();
        RipetizioneCambiata?.Invoke(this, EventArgs.Empty);
    }

    partial void OnMostraInizialeChanged(bool value) => Nascondi(ChiaveIniziale, !value);

    private void Nascondi(string id, bool nascosto)
    {
        if (nascosto) _nascosti.Add(id);
        else _nascosti.Remove(id);
        Salva(ChiavePunti, string.Join(';', _nascosti.Order()));
        Cambiato?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(HaPrecedente))]
    private void Precedente() => Indice--;
    private bool HaPrecedente() => Indice > 0;

    [RelayCommand(CanExecute = nameof(HaSuccessiva))]
    private void Successiva() => Indice++;
    private bool HaSuccessiva() => Indice < Ripetizioni.Count - 1;

    private void RiempiMisure()
    {
        RigheMisure.Clear();
        if (Indice < 0) return;
        var riga = Ripetizioni[Indice];
        var visibili = Misure.Visibili;
        foreach (string id in Misure.Ordine.Where(visibili.Contains))
        {
            var m = CatalogoMetriche.DiRipetizione.First(d => d.Id == id);
            if (!CatalogoMetriche.Mostrata(m, _serie.Metrica)) continue;
            string Con(TipoFiltro tipo)
            {
                var picco = Filtri.First(f => f.Tipo == tipo).Picchi[Indice];
                return id switch
                {
                    "v_picco" => Formato.Num(picco.VelocitaMs, m.Formato),
                    "tempo_picco_v" => Formato.Num(picco.TempoS, "0.000"),
                    _ => "",
                };
            }
            // al millesimo: con due decimali i filtri sembrerebbero uguali
            string misurata = id == "tempo_picco_v" ? Formato.Num(riga.Misure.TempoAlPiccoS, "0.000") : riga.Testi[id];
            RigheMisure.Add(new RigaMisura(m.Intestazione, misurata, Con(TipoFiltro.Media5mm), Con(TipoFiltro.Grezzo), m.Spiegazione));
        }
    }

    private string? Leggi(string chiave)
    {
        try
        {
            return _servizi.Archivio.LeggiImpostazione(chiave);
        }
        catch (SqliteException)
        {
            return null; // restano le scelte di partenza
        }
    }

    private void Salva(string chiave, string valore)
    {
        try
        {
            _servizi.Archivio.ScriviImpostazione(chiave, valore);
        }
        catch (SqliteException e)
        {
            Messaggio = $"Scelta non salvata: {e.Message}";
        }
    }
}
