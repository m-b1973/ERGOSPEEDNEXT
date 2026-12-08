using System.Globalization;
using System.Windows.Controls;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.App.ViewModels;

namespace ErgoSpeed.App.Views;

public partial class ProfiliView : UserControl
{
    private static readonly ScottPlot.Color Accento = ScottPlot.Color.FromHex("#2D9CDB");
    private static readonly ScottPlot.Color Rosso = ScottPlot.Color.FromHex("#EB5757");
    private static readonly ScottPlot.Color[] Grigi =
        [ScottPlot.Color.FromHex("#9AA0A6"), ScottPlot.Color.FromHex("#7A8088"), ScottPlot.Color.FromHex("#5F6368"),
         ScottPlot.Color.FromHex("#4A4E54")];

    private ProfiliViewModel? _vm;

    public ProfiliView()
    {
        InitializeComponent();
        Stile(GraficoCaricoVelocita.Plot, "Carico-velocità", "Carico (kg)", "m/s");
        Stile(GraficoForzaVelocita.Plot, "Forza-velocità", "Velocità (m/s)", "Forza (N)");
        Loaded += (_, _) => Attacca(DataContext as ProfiliViewModel);
        Unloaded += (_, _) => Attacca(null);
        DataContextChanged += (_, e) => { if (IsLoaded) Attacca(e.NewValue as ProfiliViewModel); };
    }

    private void Attacca(ProfiliViewModel? vm)
    {
        if (_vm is not null) _vm.GraficoAggiornato -= Disegna;
        _vm = vm;
        if (_vm is null) return;
        _vm.GraficoAggiornato += Disegna;
        Disegna(this, _vm.Grafico);
    }

    private static void Stile(ScottPlot.Plot plot, string titolo, string asseX, string asseY)
    {
        plot.FigureBackground.Color = ScottPlot.Color.FromHex("#1F2227");
        plot.DataBackground.Color = ScottPlot.Color.FromHex("#15171A");
        plot.Axes.Color(ScottPlot.Color.FromHex("#9AA0A6"));
        plot.Grid.MajorLineColor = ScottPlot.Color.FromHex("#2C3036");
        plot.Legend.BackgroundColor = ScottPlot.Color.FromHex("#1F2227");
        plot.Legend.FontColor = ScottPlot.Color.FromHex("#E8EAED");
        plot.Legend.OutlineColor = ScottPlot.Color.FromHex("#5F6368");
        plot.Title(titolo);
        plot.XLabel(asseX);
        plot.YLabel(asseY);
    }

    private void Disegna(object? sender, DatiGraficoProfili dati)
    {
        var cv = GraficoCaricoVelocita.Plot;
        var fv = GraficoForzaVelocita.Plot;
        cv.Clear();
        fv.Clear();
        if (dati.Selezionato is { } p)
        {
            for (int i = dati.Precedenti.Count - 1; i >= 0; i--)
            {
                var vecchio = dati.Precedenti[i];
                Retta(cv, vecchio.CaricoVelocita, Grigi[i % Grigi.Length], Data(vecchio.Data));
            }
            var c = p.CaricoVelocita;
            Retta(cv, c, Accento, Data(p.Data));
            var punti = cv.Add.Scatter(c.Punti.Select(x => x.CaricoKg).ToArray(), c.Punti.Select(x => x.VelocitaMs).ToArray());
            punti.LineWidth = 0;
            punti.MarkerSize = 10;
            punti.Color = Accento;
            var mvt = cv.Add.HorizontalLine(c.MvtMs);
            mvt.Color = Rosso;
            mvt.LinePattern = ScottPlot.LinePattern.Dashed;
            var unoRm = cv.Add.VerticalLine(c.UnoRmKg);
            unoRm.Color = Rosso;
            unoRm.LinePattern = ScottPlot.LinePattern.Dashed;
            double massimoV = Math.Max(c.A, c.Punti.Select(x => x.VelocitaMs).DefaultIfEmpty(0).Max());
            cv.Axes.SetLimits(0, c.UnoRmKg * 1.1, 0, massimoV * 1.1);
            if (dati.Precedenti.Count > 0) cv.ShowLegend();
            else cv.HideLegend();

            if (p.ForzaVelocita is { } f)
            {
                var retta = fv.Add.Line(0, f.F0N, f.V0Ms, 0);
                retta.Color = Accento;
                retta.LineWidth = 2;
                var puntiF = fv.Add.Scatter(f.Punti.Select(x => x.VelocitaMs).ToArray(), f.Punti.Select(x => x.ForzaN).ToArray());
                puntiF.LineWidth = 0;
                puntiF.MarkerSize = 10;
                puntiF.Color = Accento;
                fv.Axes.SetLimits(0, f.V0Ms * 1.05, 0, f.F0N * 1.1);
            }
        }
        GraficoCaricoVelocita.Refresh();
        GraficoForzaVelocita.Refresh();
    }

    /// <summary>Retta carico-velocità da carico 0 all'1RM, con la data in legenda.</summary>
    private static void Retta(ScottPlot.Plot plot, ProfiloCaricoVelocita c, ScottPlot.Color colore, string etichetta)
    {
        var linea = plot.Add.Line(0, c.A, c.UnoRmKg, c.VelocitaPrevista(c.UnoRmKg));
        linea.Color = colore;
        linea.LineWidth = 2;
        linea.LegendText = etichetta;
    }

    private static string Data(DateTime d) => d.ToString("dd/MM/yyyy", CultureInfo.CurrentCulture);
}
