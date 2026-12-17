using System.Windows.Controls;
using System.Windows;
using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.App.ViewModels;
using ErgoSpeed.Data;

namespace ErgoSpeed.App.Views;

public partial class StoricoView : UserControl
{
    private static readonly ScottPlot.Color Accento = ScottPlot.Color.FromHex("#2D9CDB");
    private static readonly ScottPlot.Color Grigio = ScottPlot.Color.FromHex("#5F6368");
    private static readonly ScottPlot.Color Arancione = ScottPlot.Color.FromHex("#F2994A");

    /// <summary>Sotto questa altezza il dettaglio scorre invece di schiacciare grafici e tabella.</summary>
    private const double AltezzaMinima = 560;

    private StoricoViewModel? _vm;
    private SerieSalvata? _serie;
    private readonly ColonneTabella _colonne;

    public StoricoView()
    {
        InitializeComponent();
        _colonne = new ColonneTabella(TabellaRipetizioni);
        Pagina.SizeChanged += (_, _) => Dettaglio.Height = Math.Max(Pagina.ActualHeight, AltezzaMinima);
        // scorrere la tabella fino alla ripetizione scelta non deve far scorrere anche la pagina
        TabellaRipetizioni.RequestBringIntoView += (_, e) => e.Handled = true;
        Stile(GraficoBarre.Plot, "V concentrica (blu) ed eccentrica (arancione)", "m/s");
        Stile(GraficoTraccia.Plot, "Posizione", "mm");
        InterazioneGrafici.Prepara(GraficoBarre, spostabile: false);
        InterazioneGrafici.Prepara(GraficoTraccia, spostabile: true);
        GraficoBarre.MouseLeftButtonUp += (_, e) =>
            _vm?.SelezionaRipetizione((int)Math.Round(InterazioneGrafici.XCliccato(GraficoBarre, e)) - 1);
        GraficoTraccia.MouseLeftButtonUp += (_, e) => _vm?.SelezionaAlTempo(InterazioneGrafici.XCliccato(GraficoTraccia, e));
        Loaded += (_, _) => Attacca(DataContext as StoricoViewModel);
        Unloaded += (_, _) => Attacca(null);
        DataContextChanged += (_, e) => { if (IsLoaded) Attacca(e.NewValue as StoricoViewModel); };
    }

    private void Attacca(StoricoViewModel? vm)
    {
        if (_vm is not null)
        {
            _vm.SerieCaricata -= Disegna;
            _vm.SelezioneCambiata -= AllaSelezione;
            _vm.ColonneCambiate -= AlCambioColonne;
            _vm.PropertyChanged -= AlCambioFiltro;
        }
        _vm = vm;
        if (_vm is null) return;
        _vm.SerieCaricata += Disegna;
        _vm.SelezioneCambiata += AllaSelezione;
        _vm.ColonneCambiate += AlCambioColonne;
        _vm.PropertyChanged += AlCambioFiltro;
        MostraAtleta();
        Disegna(this, _vm.SerieMostrata);
    }

    private void MostraColonne(object sender, RoutedEventArgs e) => RiquadroColonne.IsOpen = true;

    private void MostraEsporta(object sender, RoutedEventArgs e)
    {
        var menu = ((Button)sender).ContextMenu!;
        menu.PlacementTarget = (Button)sender;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void AlCambioColonne(object? sender, EventArgs e) => AggiornaColonne();

    private void AlCambioFiltro(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(StoricoViewModel.AtletaFiltro)) MostraAtleta();
    }

    /// <summary>Con un solo atleta nel filtro il nome su ogni riga sarebbe di troppo.</summary>
    private void MostraAtleta() =>
        ColonnaAtleta.Visibility = _vm?.AtletaFiltro?.Id is null ? Visibility.Visible : Visibility.Collapsed;

    private void AggiornaColonne()
    {
        if (_vm is not null) _colonne.Aggiorna(_vm.ColonneScelte, _vm.SerieMostrata?.Metrica ?? MetricaPrincipale.Mpv);
    }

    private static void Stile(ScottPlot.Plot plot, string titolo, string asseY)
    {
        plot.FigureBackground.Color = ScottPlot.Color.FromHex("#1F2227");
        plot.DataBackground.Color = ScottPlot.Color.FromHex("#15171A");
        plot.Axes.Color(ScottPlot.Color.FromHex("#9AA0A6"));
        plot.Grid.MajorLineColor = ScottPlot.Color.FromHex("#2C3036");
        plot.Title(titolo, 12);
        plot.YLabel(asseY);
    }

    private void AllaSelezione(object? sender, EventArgs e) => Disegna(sender, _serie);

    private void Disegna(object? sender, SerieSalvata? serie)
    {
        _serie = serie;
        AggiornaColonne();
        int scelta = _vm?.IndiceSelezionato ?? -1;
        // scelta da un grafico: la riga corrispondente deve vedersi
        if (_vm?.RipetizioneSelezionata is { } riga) TabellaRipetizioni.ScrollIntoView(riga);
        var barre = GraficoBarre.Plot;
        var traccia = GraficoTraccia.Plot;
        barre.Clear();
        traccia.Clear();
        if (serie is not null && serie.Ripetizioni.Count > 0)
        {
            if (scelta >= 0 && scelta < serie.Ripetizioni.Count)
            {
                InterazioneGrafici.Evidenzia(barre, scelta + 0.5, scelta + 1.5);
                if (serie.Campioni.Count > 1)
                {
                    var (da, a) = IntervalloRipetizione.Di(serie.Ripetizioni[scelta].Misure);
                    InterazioneGrafici.Evidenzia(traccia, da, a);
                }
            }
            var elenco = new List<ScottPlot.Bar>();
            double massimo = 0;
            for (int i = 0; i < serie.Ripetizioni.Count; i++)
            {
                var r = serie.Ripetizioni[i];
                double concentrica = r.Misure.Valore(serie.Metrica);
                double eccentrica = r.Misure.Eccentrica?.VelocitaMediaMs ?? double.NaN;
                if (double.IsFinite(concentrica))
                {
                    elenco.Add(new ScottPlot.Bar
                    {
                        Position = i + 1 - 0.2, Value = concentrica, Size = 0.38, FillColor = r.Esclusa ? Grigio : Accento,
                    });
                    massimo = Math.Max(massimo, concentrica);
                }
                if (double.IsFinite(eccentrica))
                {
                    elenco.Add(new ScottPlot.Bar
                    {
                        Position = i + 1 + 0.2, Value = eccentrica, Size = 0.38, FillColor = r.Esclusa ? Grigio : Arancione,
                    });
                    massimo = Math.Max(massimo, eccentrica);
                }
            }
            if (elenco.Count > 0) barre.Add.Bars(elenco);
            barre.Axes.SetLimits(0.4, serie.Ripetizioni.Count + 0.6, 0, massimo * 1.15 + 0.05);
            barre.Axes.Bottom.TickGenerator = LiveView.TacchePerRipetizione(serie.Ripetizioni.Count);
        }
        if (serie is { Campioni.Count: > 1 })
        {
            var linea = traccia.Add.Scatter(serie.Campioni.Select(c => c.TempoS).ToArray(),
                serie.Campioni.Select(c => c.PosizioneMm).ToArray());
            linea.MarkerSize = 0;
            linea.LineWidth = 2;
            linea.Color = Accento;
            traccia.Axes.AutoScale();
            // le attese prima e dopo la serie schiaccerebbero le curve; si possono ancora vedere trascinando il grafico
            if (IntervalloRipetizione.DellaSerie(serie.Ripetizioni.Select(r => r.Misure).ToList()) is { } intervallo)
                traccia.Axes.SetLimitsX(intervallo.Inizio, intervallo.Fine);
        }
        GraficoBarre.Refresh();
        GraficoTraccia.Refresh();
    }
}
