using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using ErgoSpeed.Reports;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.App.ViewModels;

public sealed class RigaSessioneProfilo(SessionePerProfilo s)
{
    public SessionePerProfilo Dati => s;
    public string Data => Formato.Data(s.DataOra);
    public string Tipo => s.Tipo == TipoSessione.Profilo ? "Profilo" : "Allenamento";
    public int Carichi => s.Carichi;
    public string Stato => s.ConProfilo ? "profilo già creato" : "";
}

public sealed record RigaZona(string Percentuale, string Carico, string Velocita);

/// <summary>Profilo da disegnare e i precedenti dello stesso esercizio (confronto nel tempo).</summary>
public sealed record DatiGraficoProfili(ProfiloSalvato? Selezionato, IReadOnlyList<ProfiloSalvato> Precedenti);

public sealed partial class ProfiliViewModel : ObservableObject, ISezioneAttivabile
{
    public const int PrecedentiNelGrafico = 4;

    private readonly Servizi _servizi;
    private bool _caricamento;
    private double _r2Minimo = 0.9;

    [ObservableProperty] private Atleta? _atletaSelezionato;
    [ObservableProperty] private Esercizio? _esercizioSelezionato;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProfiloAperto), nameof(TitoloProfilo))]
    [NotifyCanExecuteChangedFor(nameof(ReportPdfProfiloCommand))]
    private RigaProfilo? _profiloSelezionato;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TestoCrea), nameof(NotaSessione))]
    [NotifyCanExecuteChangedFor(nameof(CreaProfiloCommand))]
    private RigaSessioneProfilo? _sessioneSelezionata;

    [ObservableProperty] private bool _nessunaSessione;
    [ObservableProperty] private string _comeCreare = "";
    [ObservableProperty] private bool _mostraPrecedenti = true;
    [ObservableProperty] private string _dettaglioCaricoVelocita = "";
    [ObservableProperty] private string _dettaglioForzaVelocita = "";
    [ObservableProperty] private string _avvisoProfilo = "";
    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio;

    public ProfiliViewModel(Servizi servizi)
    {
        _servizi = servizi;
        _coloreMessaggio = Colori.TestoSecondario;
    }

    public ObservableCollection<Atleta> Atleti { get; } = [];
    public ObservableCollection<Esercizio> Esercizi { get; } = [];
    public ObservableCollection<RigaProfilo> Profili { get; } = [];
    public ObservableCollection<RigaSessioneProfilo> SessioniUtilizzabili { get; } = [];
    public ObservableCollection<RigaProfilo> ConfrontoEsercizi { get; } = [];
    public ObservableCollection<RigaZona> Zone { get; } = [];

    public bool ProfiloAperto => ProfiloSelezionato is not null;

    public string TitoloProfilo => ProfiloSelezionato is { } p ? $"Profilo del {p.Data} · {p.Esercizio}" : "";

    /// <summary>Il bottone dice da quale sessione nasce il profilo.</summary>
    public string TestoCrea => SessioneSelezionata is { } s ? $"Crea profilo dalla sessione del {s.Data}" : "Crea profilo";

    public string NotaSessione => SessioneSelezionata is { Dati.ConProfilo: true }
        ? "Questa sessione ha già il suo profilo (a destra). Per rifarlo, ad esempio dopo aver aggiunto serie, eliminalo prima."
        : "";

    /// <summary>Ultimo grafico calcolato: la vista lo ridisegna quando si collega.</summary>
    public DatiGraficoProfili Grafico { get; private set; } = new(null, []);

    public event EventHandler<DatiGraficoProfili>? GraficoAggiornato;

    public void Attivata()
    {
        try
        {
            _caricamento = true;
            long? atleta = AtletaSelezionato?.Id, esercizio = EsercizioSelezionato?.Id;
            _r2Minimo = _servizi.Archivio.LeggiPreferenze().R2Minimo;
            Atleti.Clear();
            foreach (var a in _servizi.Archivio.Atleti()) Atleti.Add(a);
            Esercizi.Clear();
            foreach (var e in _servizi.Archivio.Esercizi()) Esercizi.Add(e);
            AtletaSelezionato = Atleti.FirstOrDefault(a => a.Id == atleta) ?? Atleti.FirstOrDefault();
            EsercizioSelezionato = Esercizi.FirstOrDefault(e => e.Id == esercizio) ?? Esercizi.FirstOrDefault();
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
        }
        finally
        {
            _caricamento = false;
        }
        Carica(ProfiloSelezionato?.Dati.Id);
    }

    partial void OnAtletaSelezionatoChanged(Atleta? value) => Carica(null);

    partial void OnEsercizioSelezionatoChanged(Esercizio? value) => Carica(null);

    partial void OnProfiloSelezionatoChanged(RigaProfilo? value) => MostraProfilo();

    partial void OnMostraPrecedentiChanged(bool value) => MostraProfilo();

    /// <summary>Una sessione che ha già il profilo lo mostra a destra.</summary>
    partial void OnSessioneSelezionataChanged(RigaSessioneProfilo? value)
    {
        if (value is not { Dati.ConProfilo: true } s) return;
        if (Profili.FirstOrDefault(r => r.Dati.SessioneId == s.Dati.SessioneId) is { } profilo) ProfiloSelezionato = profilo;
    }

    private bool PuoCreare() => SessioneSelezionata is { Dati.ConProfilo: false };

    [RelayCommand(CanExecute = nameof(PuoCreare))]
    private void CreaProfilo()
    {
        if (SessioneSelezionata is not { } s || EsercizioSelezionato is not { } esercizio) return;
        try
        {
            var metrica = _servizi.Archivio.LeggiPreferenze().Metrica;
            var esito = new CreazioneProfilo(_servizi.Archivio).Crea(s.Dati.SessioneId, esercizio, metrica);
            Carica(esito.Profilo.Id);
            var cv = esito.Profilo.CaricoVelocita;
            Mostra($"Profilo creato: 1RM stimato {Formato.Kg(cv.UnoRmKg)}, R² {Formato.Num(cv.R2, "0.000")}." +
                   (esito.AvvisoForzaVelocita is { } avviso ? $" {avviso}" : ""), errore: false);
        }
        catch (ArgumentException e)
        {
            Mostra($"Profilo non creato: {e.Message}", errore: true);
        }
        catch (Exception e) when (e is SqliteException or KeyNotFoundException or NotSupportedException)
        {
            Mostra($"Profilo non creato: {e.Message}", errore: true);
        }
    }

    [RelayCommand]
    private void EliminaProfilo()
    {
        if (ProfiloSelezionato is not { } riga) return;
        if (MessageBox.Show(
                $"Eliminare il profilo del {riga.Data} ({riga.Esercizio})?\n\nLe serie che lo usavano come riferimento restano, " +
                "senza il collegamento al profilo. L'operazione non si può annullare.",
                "Elimina profilo", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        try
        {
            _servizi.Archivio.EliminaProfilo(riga.Dati.Id);
            Carica(null);
            Mostra("Profilo eliminato.", errore: false);
        }
        catch (SqliteException e)
        {
            Mostra(e.Message, errore: true);
        }
    }

    [RelayCommand(CanExecute = nameof(ProfiloAperto))]
    private void ReportPdfProfilo()
    {
        if (ProfiloSelezionato is not { } riga || AtletaSelezionato is not { } atleta) return;
        var esito = Esportazione.Salva("Report PDF del profilo", Esportazione.FiltroPdf,
            NomeFile.Profilo(atleta, riga.Esercizio, riga.Dati.Data, ".pdf"),
            percorso => PdfProfilo.Salva(LetturaReport.Profilo(_servizi.Archivio, riga.Dati.Id, DateTime.Now), _r2Minimo,
                percorso),
            apri: true);
        if (esito is { } e) Mostra(e.Testo, e.Errore);
    }

    private void Carica(long? daSelezionare)
    {
        if (_caricamento) return;
        Profili.Clear();
        SessioniUtilizzabili.Clear();
        ConfrontoEsercizi.Clear();
        try
        {
            if (AtletaSelezionato is { } atleta)
            {
                var nomi = Esercizi.ToDictionary(e => e.Id, e => e.Nome);
                foreach (var p in _servizi.Archivio.UltimiProfili(atleta.Id)) ConfrontoEsercizi.Add(new RigaProfilo(p, _r2Minimo, nomi));
                if (EsercizioSelezionato is { } esercizio)
                {
                    foreach (var p in _servizi.Archivio.Profili(atleta.Id, esercizio.Id)) Profili.Add(new RigaProfilo(p, _r2Minimo, nomi));
                    foreach (var s in _servizi.Archivio.SessioniPerProfilo(atleta.Id, esercizio.Id))
                        SessioniUtilizzabili.Add(new RigaSessioneProfilo(s));
                }
            }
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
        }
        var nuovo = Profili.FirstOrDefault(r => r.Dati.Id == daSelezionare) ?? Profili.FirstOrDefault();
        // prima la sessione del profilo appena creato, poi la prima ancora senza profilo: mai una scelta a caso
        var sessione = (daSelezionare is not null
                           ? SessioniUtilizzabili.FirstOrDefault(r => r.Dati.SessioneId == nuovo?.Dati.SessioneId)
                           : null)
                       ?? SessioniUtilizzabili.FirstOrDefault(r => !r.Dati.ConProfilo)
                       ?? SessioniUtilizzabili.FirstOrDefault();
        SessioneSelezionata = sessione;
        if (ReferenceEquals(nuovo, ProfiloSelezionato)) MostraProfilo();
        else ProfiloSelezionato = nuovo;
        NessunaSessione = SessioniUtilizzabili.Count == 0;
        ComeCreare = AtletaSelezionato is { } a && EsercizioSelezionato is { } es
            ? $"Nessuna sessione di {es.Nome} con almeno 3 carichi per {a.NomeCompleto}. In Allenamento spunta " +
              "«Sessione di profilo» e fai una serie per ogni carico, dal più leggero al più pesante."
            : "Scegli in alto atleta ed esercizio.";
    }

    private void MostraProfilo()
    {
        Zone.Clear();
        if (ProfiloSelezionato is not { } riga)
        {
            DettaglioCaricoVelocita = DettaglioForzaVelocita = AvvisoProfilo = "";
            Aggiorna(new DatiGraficoProfili(null, []));
            return;
        }
        var p = riga.Dati;
        var cv = p.CaricoVelocita;
        DettaglioCaricoVelocita =
            $"1RM stimato {Formato.Kg(cv.UnoRmKg)} · MVT {Formato.Num(cv.MvtMs, "0.00")} m/s · R² {Formato.Num(cv.R2, "0.000")} · " +
            $"carichi {Formato.Num(cv.CaricoMinKg, "0.#")}–{Formato.Num(cv.CaricoMaxKg, "0.#")} kg · {riga.Metrica}";
        DettaglioForzaVelocita = p.ForzaVelocita is { } f
            ? $"F0 {Formato.Num(f.F0N, "0")} N ({Formato.Num(f.F0NKg, "0.0")} N/kg) · V0 {Formato.Num(f.V0Ms, "0.00")} m/s · " +
              $"Pmax {Formato.Num(f.PmaxW, "0")} W ({Formato.Num(f.PmaxWKg, "0.0")} W/kg) · Sfv {Formato.Num(f.Sfv, "0")} N·s/m · " +
              $"carico ottimale {Formato.Kg(f.CaricoOttimaleKg)} · R² {Formato.Num(f.R2, "0.000")}"
            : "Profilo forza-velocità non disponibile: servono MPV e forza media propulsiva di almeno 3 carichi.";

        var avvisi = new List<string>();
        if (cv.R2 < _r2Minimo)
            avvisi.Add($"R² carico-velocità sotto {Formato.Num(_r2Minimo, "0.00")}: il profilo è mostrato ma non si usa come riferimento.");
        if (p.ForzaVelocita is { } fv && fv.R2 < _r2Minimo)
            avvisi.Add($"R² forza-velocità sotto {Formato.Num(_r2Minimo, "0.00")}: indicatori poco affidabili.");
        if (EsercizioSelezionato is { QuotaMassaCorporea: 0 })
            avvisi.Add("Quota di massa corporea 0%: la forza dipende solo dal carico esterno.");
        AvvisoProfilo = string.Join("\n", avvisi);

        foreach (var z in cv.TabellaZone())
            Zone.Add(new RigaZona($"{z.Percentuale}%", Formato.Kg(z.CaricoKg), $"{Formato.Num(z.VelocitaMs, "0.00")} m/s"));

        var precedenti = MostraPrecedenti
            ? Profili.Select(r => r.Dati).Where(x => x.Id != p.Id && x.Data <= p.Data).Take(PrecedentiNelGrafico).ToList()
            : [];
        Aggiorna(new DatiGraficoProfili(p, precedenti));
    }

    private void Aggiorna(DatiGraficoProfili dati)
    {
        Grafico = dati;
        GraficoAggiornato?.Invoke(this, dati);
    }

    private void Mostra(string testo, bool errore)
    {
        Messaggio = testo;
        ColoreMessaggio = errore ? Colori.Rosso : Colori.TestoSecondario;
    }
}
