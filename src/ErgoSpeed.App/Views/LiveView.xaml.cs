using System.Windows;
using System.Windows.Controls;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.App.ViewModels;

namespace ErgoSpeed.App.Views;

public partial class LiveView : UserControl
{
    private static readonly ScottPlot.Color Verde = ScottPlot.Color.FromHex("#2EB872");
    private static readonly ScottPlot.Color Giallo = ScottPlot.Color.FromHex("#F2C94C");
    private static readonly ScottPlot.Color Rosso = ScottPlot.Color.FromHex("#EB5757");
    private static readonly ScottPlot.Color Grigio = ScottPlot.Color.FromHex("#5F6368");
    private static readonly ScottPlot.Color Accento = ScottPlot.Color.FromHex("#2D9CDB");

    private LiveViewModel? _vm;

    public LiveView()
    {
        InitializeComponent();
        Stile(GraficoBarre.Plot, "Ripetizioni", "m/s");
        Stile(GraficoTraccia.Plot, "Traccia dal vivo", "posizione (mm)");
        InterazioneGrafici.Prepara(GraficoBarre, spostabile: false);
        InterazioneGrafici.Prepara(GraficoTraccia, spostabile: true);
        GraficoBarre.MouseLeftButtonUp += (_, e) =>
            _vm?.SelezionaRipetizione((int)Math.Round(InterazioneGrafici.XCliccato(GraficoBarre, e)) - 1);
        GraficoTraccia.MouseLeftButtonUp += (_, e) => _vm?.SelezionaAlTempo(InterazioneGrafici.XCliccato(GraficoTraccia, e));
        Loaded += (_, _) => Attacca(DataContext as LiveViewModel);
        Unloaded += (_, _) => Attacca(null);
        DataContextChanged += (_, e) => { if (IsLoaded) Attacca(e.NewValue as LiveViewModel); };
    }

    private void Attacca(LiveViewModel? vm)
    {
        if (_vm is not null)
        {
            _vm.BarreAggiornate -= DisegnaBarre;
            _vm.TracciaAggiornata -= DisegnaTraccia;
            _vm.SelezioneCambiata -= AllaSelezione;
        }
        _vm = vm;
        if (_vm is not null)
        {
            _vm.BarreAggiornate += DisegnaBarre;
            _vm.TracciaAggiornata += DisegnaTraccia;
            _vm.SelezioneCambiata += AllaSelezione;
            if (_vm.UltimeBarre is { } barre) DisegnaBarre(_vm, barre);
            if (_vm.UltimaTraccia is { } traccia) DisegnaTraccia(_vm, traccia);
        }
    }

    private static void Stile(ScottPlot.Plot plot, string titolo, string asseY)
    {
        plot.FigureBackground.Color = ScottPlot.Color.FromHex("#1F2227");
        plot.DataBackground.Color = ScottPlot.Color.FromHex("#15171A");
        plot.Axes.Color(ScottPlot.Color.FromHex("#9AA0A6"));
        plot.Grid.MajorLineColor = ScottPlot.Color.FromHex("#2C3036");
        plot.Title(titolo);
        plot.YLabel(asseY);
    }

    /// <summary>A serie finita la traccia mostra tutta la serie, così si vede anche una ripetizione vecchia.</summary>
    private void AllaSelezione(object? sender, EventArgs e)
    {
        if (_vm is null) return;
        if (_vm.UltimeBarre is { } barre) DisegnaBarre(_vm, barre);
        var traccia = _vm.SerieInCorso ? _vm.UltimaTraccia : _vm.TracciaSerie();
        if (traccia is not null) DisegnaTraccia(_vm, traccia);
    }

    private void DisegnaBarre(object? sender, DatiBarre dati)
    {
        bool vMedia = _vm?.MetricaSerie == MetricaPrincipale.VelocitaMedia;
        ColonnaMpv.Visibility = vMedia ? Visibility.Collapsed : Visibility.Visible;
        ColonnaVMedia.Visibility = vMedia ? Visibility.Visible : Visibility.Collapsed;
        var plot = GraficoBarre.Plot;
        plot.Clear();
        if (dati.Valori.Count > 0)
        {
            int scelta = _vm?.IndiceSelezionato ?? -1;
            if (scelta >= 0 && scelta < dati.Valori.Count) InterazioneGrafici.Evidenzia(plot, scelta + 0.5, scelta + 1.5);
            var barre = plot.Add.Bars(dati.Valori.ToArray());
            for (int i = 0; i < barre.Bars.Count; i++)
            {
                barre.Bars[i].Position = i + 1;
                barre.Bars[i].FillColor = dati.Colori[i] switch
                {
                    null => Grigio,
                    ColoreZona.Rosso => Rosso,
                    ColoreZona.Giallo => Giallo,
                    _ => Verde,
                };
            }
            if (dati.LineaSoglia is { } soglia)
            {
                var linea = plot.Add.HorizontalLine(soglia);
                linea.Color = Rosso;
                linea.LineWidth = 2;
                linea.LinePattern = ScottPlot.LinePattern.Dashed;
            }
            double massimo = Math.Max(dati.Valori.Where(double.IsFinite).DefaultIfEmpty(0).Max(), dati.LineaSoglia ?? 0);
            plot.Axes.SetLimits(0.4, dati.Valori.Count + 0.6, 0, massimo * 1.15 + 0.05);
            plot.Axes.Bottom.TickGenerator = TacchePerRipetizione(dati.Valori.Count);
        }
        GraficoBarre.Refresh();
    }

    private void DisegnaTraccia(object? sender, IReadOnlyList<PuntoTraccia> traccia)
    {
        var plot = GraficoTraccia.Plot;
        plot.Clear();
        if (traccia.Count > 1)
        {
            if (_vm?.RipetizioneSelezionata is { } scelta)
            {
                var (da, a) = IntervalloRipetizione.Di(scelta.Misure);
                if (a >= traccia[0].TempoS && da <= traccia[^1].TempoS) InterazioneGrafici.Evidenzia(plot, da, a);
            }
            double offset = _vm?.OffsetPosizioneMm ?? 0;
            double[] tempi = traccia.Select(p => p.TempoS).ToArray();
            var posizione = plot.Add.Scatter(tempi, traccia.Select(p => p.PosizioneMm - offset).ToArray());
            posizione.MarkerSize = 0;
            posizione.LineWidth = 2;
            posizione.Color = Accento;
            var velocita = plot.Add.Scatter(tempi, traccia.Select(p => p.VelocitaMs).ToArray());
            velocita.MarkerSize = 0;
            velocita.LineWidth = 2;
            velocita.Color = Giallo;
            velocita.Axes.YAxis = plot.Axes.Right;
            plot.Axes.Right.Label.Text = "velocità (m/s)";
            plot.Axes.AutoScale();
        }
        GraficoTraccia.Refresh();
    }

    /// <summary>Una tacca per ripetizione (1, 2, 3…), senza valori intermedi come 0,4 o 1,2.</summary>
    internal static ScottPlot.TickGenerators.NumericManual TacchePerRipetizione(int quante)
    {
        var tacche = new ScottPlot.TickGenerators.NumericManual();
        for (int i = 1; i <= quante; i++) tacche.AddMajor(i, i.ToString(System.Globalization.CultureInfo.CurrentCulture));
        return tacche;
    }
}
