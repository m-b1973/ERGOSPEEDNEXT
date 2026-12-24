using System.Collections.ObjectModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.App.ViewModels;

/// <summary>Una sessione da includere o no nell'andamento.</summary>
public sealed partial class SessioneDaConfrontare(RiepilogoSessione s, bool scelta) : ObservableObject
{
    public long Id => s.Id;
    public string Testo => Formato.Data(s.DataOra) + (s.NumeroSerie == 1 ? " · 1 serie" : $" · {s.NumeroSerie} serie");
    public string? Note => string.IsNullOrWhiteSpace(s.Note) ? null : s.Note;
    [ObservableProperty] private bool _scelta = scelta;
}

/// <summary>Una riga della tabella: una sessione (o la variazione) con un testo per ogni carico.</summary>
public sealed record RigaAndamento(string Sessione, IReadOnlyList<string> Valori, bool Riepilogo);

public sealed partial class AndamentoViewModel : ObservableObject
{
    /// <summary>Sessioni spuntate all'apertura: quella aperta e le precedenti.</summary>
    private const int ScelteIniziali = 10;

    private readonly Servizi _servizi;
    private readonly RiepilogoSessione _partenza;
    private readonly AndamentoSessioni _calcolo;
    private bool _caricamento;
    private readonly double _tolleranzaProfondita = 30;

    [ObservableProperty] private Voce? _esercizio;
    [ObservableProperty] private MisuraAndamento? _misura;
    [ObservableProperty] private string _avvisoProfondita = "";
    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio = Colori.TestoSecondario;

    public AndamentoViewModel(Servizi servizi, RiepilogoSessione partenza, long? esercizio)
    {
        _servizi = servizi;
        _partenza = partenza;
        _calcolo = new AndamentoSessioni(servizi.Archivio);
        Titolo = $"Andamento di {partenza.NomeAtleta}";
        try
        {
            var preferenze = servizi.Archivio.LeggiPreferenze();
            Misure = AndamentoSessioni.Misure(preferenze.Metrica);
            _tolleranzaProfondita = preferenze.ToleranzaProfonditaMm;
            foreach (var e in servizi.Archivio.Esercizi()
                         .Where(e => servizi.Archivio.Sessioni(new FiltroSessioni(partenza.AtletaId, e.Id), 1).Count > 0))
                Esercizi.Add(new Voce(e.Nome, e.Id));
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
        }
        _misura = Misure.FirstOrDefault();
        Esercizio = Esercizi.FirstOrDefault(e => e.Id == esercizio) ?? Esercizi.FirstOrDefault();
    }

    public string Titolo { get; }
    public ObservableCollection<Voce> Esercizi { get; } = [];
    public IReadOnlyList<MisuraAndamento> Misure { get; } = [];
    public ObservableCollection<SessioneDaConfrontare> Sessioni { get; } = [];
    public IReadOnlyList<RigaAndamento> Righe { get; private set; } = [];

    /// <summary>Ultimo calcolo; null se meno di due sessioni scelte.</summary>
    public Andamento? Esito { get; private set; }

    public event EventHandler? Aggiornato;

    partial void OnEsercizioChanged(Voce? value)
    {
        Sessioni.Clear();
        if (value?.Id is not { } id) return;
        try
        {
            var elenco = _servizi.Archivio.Sessioni(new FiltroSessioni(_partenza.AtletaId, id));
            // la sessione aperta e le precedenti; se sono poche si completa con quelle più recenti
            var scelte = elenco.Where(s => s.DataOra <= _partenza.DataOra).Take(ScelteIniziali).Select(s => s.Id).ToHashSet();
            if (scelte.Count < 2) scelte = elenco.TakeLast(ScelteIniziali).Select(s => s.Id).ToHashSet();
            foreach (var s in elenco)
            {
                var riga = new SessioneDaConfrontare(s, scelte.Contains(s.Id));
                riga.PropertyChanged += (_, _) => Calcola();
                Sessioni.Add(riga);
            }
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
            return;
        }
        Calcola();
    }

    partial void OnMisuraChanged(MisuraAndamento? value) => Calcola();

    [RelayCommand]
    private void Ultime5() => Scegli(5);

    [RelayCommand]
    private void Tutte() => Scegli(int.MaxValue);

    [RelayCommand]
    private void Nessuna() => Scegli(0);

    private void Scegli(int quante)
    {
        _caricamento = true;
        for (int i = 0; i < Sessioni.Count; i++) Sessioni[i].Scelta = i < quante;
        _caricamento = false;
        Calcola();
    }

    private void Calcola()
    {
        if (_caricamento) return;
        Esito = null;
        Righe = [];
        AvvisoProfondita = "";
        var scelte = Sessioni.Where(s => s.Scelta).Select(s => s.Id).ToList();
        if (Sessioni.Count < 2) Mostra("C'è una sola sessione di questo esercizio: serve almeno un'altra per il confronto.", errore: false);
        else if (scelte.Count < 2) Mostra("Spunta almeno due sessioni nell'elenco a sinistra.", errore: false);
        else if (Esercizio?.Id is { } esercizio && Misura is { } misura)
        {
            try
            {
                Esito = _calcolo.Calcola(scelte, esercizio, misura);
                Righe = CreaRighe(Esito);
                AvvisoProfondita = TestoProfondita(Esito, _tolleranzaProfondita);
                Mostra("", errore: false);
            }
            catch (Exception e) when (e is ArgumentException or SqliteException or KeyNotFoundException or NotSupportedException)
            {
                Mostra($"Confronto non possibile: {e.Message}", errore: true);
            }
        }
        Aggiornato?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Le sessioni che a un carico sono scese diversamente dalle altre: lì il confronto non è a parità di movimento.</summary>
    private static string TestoProfondita(Andamento a, double tolleranza)
    {
        var fuori = a.ProfonditaFuori(tolleranza);
        if (fuori.Count == 0) return "";
        string elenco = string.Join("; ", fuori.GroupBy(f => f.CaricoKg).Select(g =>
            $"{Formato.Kg(g.Key)}: " + string.Join(", ", g.Select(f =>
                $"{a.Sessioni[f.Sessione].Sessione.DataOra:dd/MM} {Formato.Num(f.ProfonditaMm, "0")} mm")) +
            $" (mediana {Formato.Num(g.First().MedianaMm, "0")} mm)"));
        return $"⚠ Profondità diversa (oltre ± {Formato.Num(tolleranza, "0")} mm): {elenco}. Per questi carichi il confronto non è " +
               "a parità di movimento.";
    }

    private static List<RigaAndamento> CreaRighe(Andamento a)
    {
        string Delta(double carico) => a.Variazione(carico) is not { } v ? "–"
            : Formato.Num(v.Differenza, $"+{a.Misura.Formato};-{a.Misura.Formato};{a.Misura.Formato}") +
              (double.IsFinite(v.Frazione) ? $" ({Formato.Num(v.Frazione * 100, "+0.0;-0.0;0.0")}%)" : "");
        var righe = new List<RigaAndamento> { new("Dalla prima all'ultima", a.Carichi.Select(Delta).ToList(), true) };
        // la più recente in alto, come nell'elenco delle sessioni
        for (int i = a.Sessioni.Count - 1; i >= 0; i--)
        {
            int n = i;
            righe.Add(new RigaAndamento(Formato.Data(a.Sessioni[i].Sessione.DataOra),
                a.Carichi.Select(c => Formato.Num(a.Valore(n, c), a.Misura.Formato)).ToList(), false));
        }
        return righe;
    }

    private void Mostra(string testo, bool errore)
    {
        Messaggio = testo;
        ColoreMessaggio = errore ? Colori.Rosso : Colori.TestoSecondario;
    }
}
