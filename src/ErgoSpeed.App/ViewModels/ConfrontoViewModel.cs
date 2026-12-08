using System.Collections.ObjectModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.App.ViewModels;

public sealed class RigaConfrontoVista(RigaConfronto r)
{
    public string Carico => Formato.Kg(r.CaricoKg);
    public string MiglioreA => Formato.Num(r.MiglioreA, "0.00");
    public string MiglioreB => Formato.Num(r.MiglioreB, "0.00");
    public string Differenza => double.IsFinite(r.DifferenzaMs)
        ? $"{Formato.Num(r.DifferenzaMs, "+0.00;-0.00;0.00")} m/s ({Formato.Num(r.DifferenzaPercento * 100, "+0.0;-0.0;0.0")}%)"
        : "–";
    public string EccentricaA => Formato.Num(r.EccentricaA, "0.00");
    public string EccentricaB => Formato.Num(r.EccentricaB, "0.00");
}

public sealed partial class ConfrontoViewModel : ObservableObject
{
    private readonly Servizi _servizi;
    private readonly RiepilogoSessione _a;

    [ObservableProperty] private RigaSessione? _sessioneB;
    [ObservableProperty] private Voce? _esercizio;
    [ObservableProperty] private string _intestazione = "";
    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio;

    public ConfrontoViewModel(Servizi servizi, RiepilogoSessione sessioneA)
    {
        _servizi = servizi;
        _a = sessioneA;
        _coloreMessaggio = Colori.TestoSecondario;
        SessioneA = $"A: {Formato.Data(sessioneA.DataOra)} · {sessioneA.Esercizi}";
        try
        {
            foreach (var s in _servizi.Archivio.Sessioni(new FiltroSessioni(AtletaId: sessioneA.AtletaId)).Where(s => s.Id != sessioneA.Id))
                AltreSessioni.Add(new RigaSessione(s));
            foreach (var e in _servizi.Archivio.SerieDellaSessione(sessioneA.Id).DistinctBy(s => s.EsercizioId))
                Esercizi.Add(new Voce(e.NomeEsercizio, e.EsercizioId));
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
        }
        if (AltreSessioni.Count == 0) Mostra("Non ci sono altre sessioni di questo atleta da confrontare.", errore: false);
        _esercizio = Esercizi.FirstOrDefault();
        SessioneB = AltreSessioni.FirstOrDefault(s => s.Dati.DataOra < sessioneA.DataOra) ?? AltreSessioni.FirstOrDefault();
    }

    public string SessioneA { get; }
    public ObservableCollection<RigaSessione> AltreSessioni { get; } = [];
    public ObservableCollection<Voce> Esercizi { get; } = [];
    public ObservableCollection<RigaConfrontoVista> Righe { get; } = [];

    /// <summary>Ultimo confronto calcolato; la finestra lo ridisegna quando si apre.</summary>
    public EsitoConfronto? Esito { get; private set; }

    public event EventHandler<EsitoConfronto?>? ConfrontoAggiornato;

    partial void OnSessioneBChanged(RigaSessione? value) => Calcola();

    partial void OnEsercizioChanged(Voce? value) => Calcola();

    private void Calcola()
    {
        Righe.Clear();
        Esito = null;
        if (SessioneB is { } b && Esercizio?.Id is { } esercizio)
        {
            try
            {
                var metrica = _servizi.Archivio.LeggiPreferenze().Metrica;
                Esito = new ConfrontoSessioni(_servizi.Archivio).Calcola(_a.Id, b.Id, esercizio, metrica);
                foreach (var r in Esito.Righe) Righe.Add(new RigaConfrontoVista(r));
                Intestazione = $"A = {Formato.Data(Esito.A.DataOra)} · B = {Formato.Data(Esito.B.DataOra)} · " +
                               $"migliore per carico ({(metrica == MetricaPrincipale.Mpv ? "MPV" : "velocità media")}, m/s), " +
                               "differenza B − A, velocità media eccentrica";
                if (Esito.Righe.Count == 0) Mostra("Nessuna serie di questo esercizio nelle due sessioni.", errore: false);
                else Mostra("", errore: false);
            }
            catch (Exception e) when (e is ArgumentException or SqliteException or KeyNotFoundException or NotSupportedException)
            {
                Mostra($"Confronto non possibile: {e.Message}", errore: true);
            }
        }
        ConfrontoAggiornato?.Invoke(this, Esito);
    }

    private void Mostra(string testo, bool errore)
    {
        Messaggio = testo;
        ColoreMessaggio = errore ? Colori.Rosso : Colori.TestoSecondario;
    }
}
