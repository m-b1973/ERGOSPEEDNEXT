using System.Collections.ObjectModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using ErgoSpeed.Reports;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.App.ViewModels;

/// <summary>Una curva di velocità che si può accendere o spegnere.</summary>
public sealed partial class FiltroAnalisi(TipoFiltro tipo, string nome, string breve, string colore, string coloreSeconda, CurvaVelocita curva,
    IReadOnlyList<ContestoMetrica?> misure) : ObservableObject
{
    public TipoFiltro Tipo => tipo;
    public string Nome => nome;
    public string Breve => breve;
    public string Colore => colore;
    /// <summary>Lo stesso filtro sulla ripetizione di confronto.</summary>
    public string ColoreSeconda => coloreSeconda;
    public CurvaVelocita Curva => curva;
    /// <summary>Le misure di ogni ripetizione con questo filtro: a 10 Hz quelle salvate; null dove la salita non si riconosce.</summary>
    public IReadOnlyList<ContestoMetrica?> Misure => misure;
    [ObservableProperty] private bool _visibile;

    /// <summary>Numeri delle due ripetizioni accanto ai colori; vuoti senza confronto.</summary>
    [ObservableProperty] private string _numeroPrima = "";
    [ObservableProperty] private string _numeroSeconda = "";
}

/// <summary>Un punto chiave nella tabella: il numero è lo stesso scritto sul grafico.</summary>
public sealed partial class RigaPunto(int numero, PuntoChiave punto, double origineS, double xSeconda, bool visibile) : ObservableObject
{
    public int Numero => numero;
    public PuntoChiave Punto => punto;
    public double X => punto.TempoS - origineS;
    public string Nome => punto.Nome;
    public string Tempo => Formato.Num(X, "0.000");
    /// <summary>Lo stesso punto nella ripetizione di confronto, sull'asse del tempo del grafico.</summary>
    public string TempoSeconda => double.IsNaN(xSeconda) ? "–" : Formato.Num(xSeconda, "0.000");
    public string Posizione => Formato.Num(Math.Round(punto.PosizioneMm) + 0.0, "0");
    public string Velocita => Formato.Num(punto.VelocitaMs, "0.00");
    [ObservableProperty] private bool _visibile = visibile;
}

/// <summary>Una misura: a 10 Hz è quella salvata; con gli altri filtri è ricalcolata da capo, solo per confronto.</summary>
public sealed record RigaMisura(string Nome, string Hz10, string Media5, string Grezzo, string Seconda, string Differenza, string Spiegazione);

/// <summary>La ripetizione sovrapposta; i punti sono a 10 Hz. OrigineS è l'istante della serie che cade sullo zero del grafico.</summary>
public sealed record RipetizioneConfronto(int Indice, double OrigineS, double InizioX, double FineX, IReadOnlyList<PuntoChiave> Punti);

/// <summary>Punto fatto coincidere nelle due ripetizioni.</summary>
public sealed record VoceAllineamento(TipoPunto Tipo, string Nome)
{
    public override string ToString() => Nome;
}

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
    private readonly string _nomeFile;

    /// <summary>L'indice, da 0, della ripetizione mostrata.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PrecedenteCommand), nameof(SuccessivaCommand))]
    private int _indice = -1;

    /// <summary>Voce del menu «Confronta con»: 0 = nessuna, poi le ripetizioni da 1.</summary>
    [ObservableProperty] private int _voceConfronto;

    [ObservableProperty] private VoceAllineamento _allineamento;

    [ObservableProperty] private bool _mostraIniziale;
    [ObservableProperty] private string _messaggio = "";

    public AnalisiRipetizioneViewModel(Servizi servizi, string titolo, SerieSalvata serie, Esercizio esercizio,
        IReadOnlyList<RigaRipetizioneStorico> ripetizioni, int indice, ProfiloCaricoVelocita? profilo, string nomeFile = "Analisi")
    {
        _servizi = servizi;
        _serie = serie;
        _versoAlto = esercizio.ConcentricaVersoAlto;
        Titolo = titolo;
        _nomeFile = nomeFile;
        _allineamento = Allineamenti[0];
        Ripetizioni = ripetizioni;
        Segnale = ElaborazioneSegnale.Elabora(serie.Campioni);

        // serie intera: profondità e perdita dipendono anche dalle altre ripetizioni
        var salvate = serie.Ripetizioni.Select(r => r.Misure).ToList();
        double massaCorporea = ripetizioni[0].Contesto.MassaCorporeaKg;
        double massaSistema = serie.CaricoKg + esercizio.QuotaMassaCorporea * massaCorporea;
        var parametri = ParametriEsercizio.Da(esercizio, servizi.Archivio.LeggiRilevamento());
        var scelti = Leggi(ChiaveFiltri)?.Split(';');
        foreach (var (tipo, nome, breve, colore, coloreSeconda) in new[]
                 {
                     (TipoFiltro.Hz10, "10 Hz (misure)", "10 Hz", "#2D9CDB", "#E24D8B"),
                     (TipoFiltro.Media5mm, "Media 5 mm", "5 mm", "#F2994A", "#B9E769"),
                     (TipoFiltro.Grezzo, "Senza filtro", "grezzo", "#9AA0A6", "#E8EAED"),
                 })
        {
            var curva = tipo == TipoFiltro.Hz10
                ? new CurvaVelocita(Enumerable.Range(0, Segnale.Lunghezza).Select(Segnale.Tempo).ToArray(), Segnale.VelocitaMs)
                : ConfrontoFiltri.Velocita(serie.Campioni, tipo);
            IReadOnlyList<ContestoMetrica?> misure = tipo == TipoFiltro.Hz10
                ? ripetizioni.Select(r => (ContestoMetrica?)r.Contesto).ToList()
                : ContestiMetriche.Rimisurate(serie, AnalisiSerie.Rimisura(ConfrontoFiltri.Segnale(serie.Campioni, tipo), salvate, parametri, massaSistema),
                    massaCorporea, profilo, esercizio.MvtMs);
            var f = new FiltroAnalisi(tipo, nome, breve, colore, coloreSeconda, curva, misure)
            {
                Visibile = scelti?.Contains(tipo.ToString()) ?? true,
            };
            f.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName != nameof(FiltroAnalisi.Visibile)) return;
                Salva(ChiaveFiltri, string.Join(';', Filtri.Where(x => x.Visibile).Select(x => x.Tipo)));
                OnPropertyChanged(nameof(ConMedia5));
                OnPropertyChanged(nameof(ConGrezzo));
                if (InConfronto) RiempiMisure(); // nel confronto ogni filtro ha le sue righe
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

    public IReadOnlyList<string> VociConfronto => ["— nessuna —", .. Ripetizioni.Select(r => $"Ripetizione {r.Numero}")];

    public IReadOnlyList<VoceAllineamento> Allineamenti { get; } =
    [
        new(TipoPunto.InizioSalita, "inizio salita"),
        new(TipoPunto.InizioDiscesa, "inizio discesa"),
        new(TipoPunto.Picco, "picco di velocità"),
    ];

    /// <summary>La seconda ripetizione; null se non è scelta o è la stessa.</summary>
    public RipetizioneConfronto? Confronto { get; private set; }
    public bool InConfronto => Confronto is not null;

    public ObservableCollection<RigaPunto> Punti { get; } = [];
    public ObservableCollection<RigaMisura> RigheMisure { get; } = [];

    /// <summary>Quali misure mostrare in tabella e in che ordine, ricordate a parte da Storico e Allenamento.</summary>
    public SceltaColonne Misure { get; }

    /// <summary>I tempi mostrati partono dall'inizio della ripetizione.</summary>
    public double OrigineS { get; private set; }

    /// <summary>Posizione del filo che vale 0 nella finestra: lo zero del sensore non dice niente a chi legge.</summary>
    public double ZeroMm { get; private set; }

    /// <summary>true se lo zero è la posizione iniziale della serie, false se è l'inizio della salita.</summary>
    public bool HaIniziale { get; private set; }

    public string TitoloPosizione => HaIniziale ? "Posizione (mm dalla posizione iniziale)" : "Posizione (mm dall'inizio della salita)";

    /// <summary>La posizione del filo campione per campione, contata da ZeroMm.</summary>
    public double[] QuoteMm { get; private set; } = [];

    /// <summary>Dall'inizio della ripetizione al suo punto più alto, nei tempi mostrati; con un confronto le contiene entrambe.</summary>
    public (double Da, double A) Estremi { get; private set; }

    /// <summary>Cambiata la ripetizione, quella di confronto o l'allineamento: i grafici le inquadrano da capo.</summary>
    public event EventHandler? RipetizioneCambiata;

    /// <summary>Cambiati filtri o punti: i grafici si ridisegnano senza perdere l'ingrandimento.</summary>
    public event EventHandler? Cambiato;

    partial void OnIndiceChanged(int value) => Prepara();
    partial void OnVoceConfrontoChanged(int value) => Prepara();
    partial void OnAllineamentoChanged(VoceAllineamento value) => Prepara();

    private void Prepara()
    {
        // il menu, mentre si svuota, passa da −1
        if (Indice < 0 || Indice >= Ripetizioni.Count) return;
        var r = Ripetizioni[Indice].Misure;
        var (inizio, fine) = IntervalloRipetizione.Di(r);
        OrigineS = inizio;
        (ZeroMm, HaIniziale) = PuntiChiave.Zero(Segnale, Ripetizioni.Select(x => x.Misure).ToList(), Indice, _versoAlto);
        QuoteMm = Segnale.PosizioneM.Select(p => p * 1000 - ZeroMm).ToArray();
        Punti.Clear();
        var punti = PuntiDi(r);
        Confronto = PreparaConfronto(punti);
        foreach (var p in punti)
        {
            double seconda = Confronto?.Punti.FirstOrDefault(q => q.Tipo == p.Tipo) is { } q ? q.TempoS - Confronto.OrigineS : double.NaN;
            var riga = new RigaPunto(Punti.Count + 1, p, inizio, seconda, !_nascosti.Contains(p.Tipo.ToString()));
            riga.PropertyChanged += (_, _) => Nascondi(p.Tipo.ToString(), !riga.Visibile);
            Punti.Add(riga);
        }
        double durata = Math.Max(fine - inizio, Punti.Count > 0 ? Punti[^1].X : 0);
        Estremi = (Math.Min(0, Confronto?.InizioX ?? 0), Math.Max(durata, Confronto?.FineX ?? 0));
        OnPropertyChanged(nameof(HaIniziale));
        OnPropertyChanged(nameof(TitoloPosizione));
        OnPropertyChanged(nameof(InConfronto));
        foreach (var f in Filtri)
        {
            f.NumeroPrima = InConfronto ? $"{Indice + 1}" : "";
            f.NumeroSeconda = InConfronto ? $"{Confronto!.Indice + 1}" : "";
        }
        RiempiMisure();
        RipetizioneCambiata?.Invoke(this, EventArgs.Empty);
    }

    private List<PuntoChiave> PuntiDi(Ripetizione r) =>
        PuntiChiave.Di(Segnale, r, _versoAlto).Select(p => p with { PosizioneMm = p.PosizioneMm - ZeroMm }).ToList();

    private RipetizioneConfronto? PreparaConfronto(IReadOnlyList<PuntoChiave> prima)
    {
        int i = VoceConfronto - 1;
        if (i < 0 || i >= Ripetizioni.Count || i == Indice || Allineamento is null) return null;
        var r = Ripetizioni[i].Misure;
        var punti = PuntiDi(r);
        double origine = OrigineS + PuntiChiave.Scarto(prima, punti, Allineamento.Tipo);
        var (inizio, fine) = IntervalloRipetizione.Di(r);
        return new RipetizioneConfronto(i, origine, inizio - origine, Math.Max(fine, punti.Count > 0 ? punti[^1].TempoS : fine) - origine, punti);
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
        var visibili = Misure.Visibili;
        foreach (string id in Misure.Ordine.Where(visibili.Contains))
        {
            var m = CatalogoMetriche.DiRipetizione.First(d => d.Id == id);
            if (!CatalogoMetriche.Mostrata(m, _serie.Metrica)) continue;
            // al millesimo: con due decimali i filtri sembrerebbero uguali
            string formato = id == "tempo_picco_v" ? "0.000" : m.Formato;
            // la differenza si fa sui numeri arrotondati, così torna con quelli che si leggono accanto
            int decimali = formato.Contains('.') ? formato.Length - formato.IndexOf('.') - 1 : 0;
            double Letto(double v) => Math.Round(v, decimali, MidpointRounding.AwayFromZero);
            double Misurato(TipoFiltro tipo, int indice) => Filtri.First(f => f.Tipo == tipo).Misure[indice] is { } x ? Letto(m.Valore!(x)) : double.NaN;
            if (Confronto is not { } c)
            {
                string Con(TipoFiltro tipo) => Formato.Num(Misurato(tipo, Indice), formato);
                RigheMisure.Add(new RigaMisura(m.Intestazione, Con(TipoFiltro.Hz10), Con(TipoFiltro.Media5mm),
                    Con(TipoFiltro.Grezzo), "", "", m.Spiegazione));
                continue;
            }
            void Confronta(string nome, double prima, double seconda) =>
                RigheMisure.Add(new RigaMisura(nome, Formato.Num(prima, formato), "", "", Formato.Num(seconda, formato),
                    Formato.Num(Math.Round(seconda - prima, decimali), $"+{formato};−{formato};{formato}"), m.Spiegazione));
            Confronta(m.Intestazione, Misurato(TipoFiltro.Hz10, Indice), Misurato(TipoFiltro.Hz10, c.Indice));
            foreach (var f in Filtri.Where(f => f.Visibile && f.Tipo != TipoFiltro.Hz10))
                Confronta($"    con {(f.Tipo == TipoFiltro.Media5mm ? "media 5 mm" : "segnale grezzo")}", Misurato(f.Tipo, Indice), Misurato(f.Tipo, c.Indice));
        }
    }

    /// <summary>Salva in PDF quello che si vede: Da e A sono gli estremi del tempo inquadrato.</summary>
    public void SalvaPdf(double da, double a)
    {
        string quali = Confronto is { } c ? $"ripetizioni {Indice + 1} e {c.Indice + 1}" : $"ripetizione {Indice + 1}";
        var esito = Esportazione.Salva("Analisi della ripetizione in PDF", Esportazione.FiltroPdf, NomeFile.Pulito($"{_nomeFile} {quali}") + ".pdf",
            percorso => PdfAnalisi.Salva(DatiPdf(da, a), percorso), apri: true);
        if (esito is { } e) Messaggio = e.Testo;
    }

    public DatiAnalisi DatiPdf(double da, double a)
    {
        var accesi = Filtri.Where(f => f.Visibile).ToList();
        string Quale(int indice) => InConfronto ? $"rip. {indice + 1}, " : "";
        // tinte più scure di quelle a schermo, per il foglio bianco
        static string Stampa(TipoFiltro tipo, bool seconda) => tipo switch
        {
            TipoFiltro.Hz10 => seconda ? "#C2337A" : "#2D7DD2",
            TipoFiltro.Media5mm => seconda ? "#3F6B00" : "#D9730D",
            _ => seconda ? "#202124" : "#8A8F95",
        };
        static double[] Da0(double[] tempi, double origine) => tempi.Select(t => t - origine).ToArray();
        CurvaAnalisi Velocita(FiltroAnalisi f, int indice, double origine, bool seconda) => new(Quale(indice) + f.Nome, Stampa(f.Tipo, seconda),
            Da0(f.Curva.TempiS, origine), f.Curva.VelocitaMs, (f.Tipo == TipoFiltro.Hz10 ? 2 : 1.2f) + (seconda ? 0.4f : 0), seconda);
        double[] tempi = Filtri[0].Curva.TempiS;
        CurvaAnalisi Posizione(int indice, double origine, bool seconda) =>
            new($"rip. {indice + 1}", Stampa(TipoFiltro.Hz10, seconda), Da0(tempi, origine), QuoteMm, seconda ? 2.4f : 2, seconda);

        List<CurvaAnalisi> velocita = [.. accesi.Select(f => Velocita(f, Indice, OrigineS, false))];
        List<CurvaAnalisi> posizione = [Posizione(Indice, OrigineS, false)];
        var c = Confronto;
        if (c is not null)
        {
            velocita.AddRange(accesi.Select(f => Velocita(f, c.Indice, c.OrigineS, true)));
            posizione.Add(Posizione(c.Indice, c.OrigineS, true));
        }

        var punti = Punti.Where(p => p.Visibile).ToList();
        IReadOnlyList<string> SenzaVuote(params string?[] celle) => celle.OfType<string>().ToList();
        var tabellaPunti = new TabellaAnalisi(SenzaVuote("N°", "Punto", "s", c is null ? null : $"s rip. {c.Indice + 1}", "mm", "m/s"),
            punti.Select(p => SenzaVuote($"{p.Numero}", p.Nome, p.Tempo, c is null ? null : p.TempoSeconda, p.Posizione, p.Velocita)).ToList());
        var tabellaMisure = c is null
            ? new TabellaAnalisi(SenzaVuote("Misura", "10 Hz", ConMedia5 ? "5 mm" : null, ConGrezzo ? "Grezzo" : null),
                RigheMisure.Select(m => SenzaVuote(m.Nome, m.Hz10, ConMedia5 ? m.Media5 : null, ConGrezzo ? m.Grezzo : null)).ToList())
            : new TabellaAnalisi(["Misura", $"Rip. {Indice + 1}", $"Rip. {c.Indice + 1}", "Diff."],
                RigheMisure.Select(m => SenzaVuote(m.Nome, m.Hz10, m.Seconda, m.Differenza)).ToList());

        string nota = "I tempi partono dall'inizio della ripetizione" + (c is null ? "" : $" {Indice + 1}; le due ripetizioni sono allineate su: {Allineamento.Nome}") +
            $". Le posizioni si contano {(HaIniziale ? "dalla posizione iniziale" : "dall'inizio della salita")}. Punti e misure sono a 10 Hz, come quelle salvate." + (ConMedia5 || ConGrezzo
                ? " I valori con media 5 mm e segnale grezzo sono ricalcolati solo per confronto: lì la spinta può risultare finita troppo presto, " +
                  "e ne risentono MPV, % propulsiva, potenza e perdita; nei salti anche spostamento, durata e V media."
                : "");
        return new DatiAnalisi(Titolo, c is null ? Voci[Indice] : $"Ripetizione {Indice + 1} a confronto con la {c.Indice + 1} (tratteggiata)",
            velocita, posizione, da, a, HaIniziale && MostraIniziale ? 0 : null,
            punti.Select(p => new PuntoAnalisi(p.Numero, p.X, p.Punto.PosizioneMm, p.Punto.VelocitaMs,
                c?.Punti.FirstOrDefault(q => q.Tipo == p.Punto.Tipo) is { } q ? (q.TempoS - c.OrigineS, q.PosizioneMm, q.VelocitaMs) : null)).ToList(),
            tabellaPunti, tabellaMisure, nota);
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
