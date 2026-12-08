using System.Windows.Controls;
using ErgoSpeed.App.ViewModels;
using ErgoSpeed.Data;

namespace ErgoSpeed.App.Views;

public partial class StoricoView : UserControl
{
    private static readonly ScottPlot.Color Accento = ScottPlot.Color.FromHex("#2D9CDB");
    private static readonly ScottPlot.Color Grigio = ScottPlot.Color.FromHex("#5F6368");

    private StoricoViewModel? _vm;

    public StoricoView()
    {
        InitializeComponent();
        Stile(GraficoBarre.Plot, "Ripetizioni", "m/s");
        Stile(GraficoTraccia.Plot, "Posizione", "mm");
        Loaded += (_, _) => Attacca(DataContext as StoricoViewModel);
        Unloaded += (_, _) => Attacca(null);
        DataContextChanged += (_, e) => { if (IsLoaded) Attacca(e.NewValue as StoricoViewModel); };
    }

    private void Attacca(StoricoViewModel? vm)
    {
        if (_vm is not null) _vm.SerieCaricata -= Disegna;
        _vm = vm;
        if (_vm is null) return;
        _vm.SerieCaricata += Disegna;
        Disegna(this, _vm.SerieMostrata);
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

    private void Disegna(object? sender, SerieSalvata? serie)
    {
        var barre = GraficoBarre.Plot;
        var traccia = GraficoTraccia.Plot;
        barre.Clear();
        traccia.Clear();
        if (serie is not null && serie.Ripetizioni.Count > 0)
        {
            var valori = serie.Ripetizioni.Select(r => r.Misure.Valore(serie.Metrica)).ToArray();
            var grafico = barre.Add.Bars(valori.Select(v => double.IsFinite(v) ? v : 0).ToArray());
            for (int i = 0; i < grafico.Bars.Count; i++)
            {
                grafico.Bars[i].Position = i + 1;
                grafico.Bars[i].FillColor = serie.Ripetizioni[i].Esclusa ? Grigio : Accento;
            }
            double massimo = valori.Where(double.IsFinite).DefaultIfEmpty(0).Max();
            barre.Axes.SetLimits(0.4, valori.Length + 0.6, 0, massimo * 1.15 + 0.05);
            barre.Axes.Bottom.TickGenerator = LiveView.TacchePerRipetizione(valori.Length);
        }
        if (serie is { Campioni.Count: > 1 })
        {
            var linea = traccia.Add.Scatter(serie.Campioni.Select(c => c.TempoS).ToArray(),
                serie.Campioni.Select(c => c.PosizioneMm).ToArray());
            linea.MarkerSize = 0;
            linea.LineWidth = 2;
            linea.Color = Accento;
            traccia.Axes.AutoScale();
        }
        GraficoBarre.Refresh();
        GraficoTraccia.Refresh();
    }
}
