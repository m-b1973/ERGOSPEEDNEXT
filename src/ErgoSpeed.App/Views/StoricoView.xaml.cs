using System.Windows.Controls;
using ErgoSpeed.App.ViewModels;
using ErgoSpeed.Data;

namespace ErgoSpeed.App.Views;

public partial class StoricoView : UserControl
{
    private static readonly ScottPlot.Color Accento = ScottPlot.Color.FromHex("#2D9CDB");
    private static readonly ScottPlot.Color Grigio = ScottPlot.Color.FromHex("#5F6368");
    private static readonly ScottPlot.Color Arancione = ScottPlot.Color.FromHex("#F2994A");

    private StoricoViewModel? _vm;

    public StoricoView()
    {
        InitializeComponent();
        Stile(GraficoBarre.Plot, "Ripetizioni: concentrica (blu) ed eccentrica (arancione)", "m/s");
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
        }
        GraficoBarre.Refresh();
        GraficoTraccia.Refresh();
    }
}
