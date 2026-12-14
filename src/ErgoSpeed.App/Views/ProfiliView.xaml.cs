using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.App.ViewModels;
using ErgoSpeed.Reports;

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
        Stile(GraficoCaricoVelocita.Plot, "Carico-velocità", "Velocità (m/s)", "Carico extra (kg)");
        Stile(GraficoForzaVelocita.Plot, "Forza-velocità", "Velocità (m/s)", "Forza (N)");
        Stile(GraficoCaricoPotenza.Plot, "Carico-potenza", "Carico (kg)", "Potenza (W)");
        Stile(GraficoPotenzaVelocita.Plot, "Potenza-velocità", "Velocità (m/s)", "Potenza (W)");
        // grafici fermi (niente zoom o trascinamento): la rotella deve far scorrere la pagina, non il grafico
        foreach (var grafico in new[] { GraficoCaricoVelocita, GraficoForzaVelocita, GraficoCaricoPotenza, GraficoPotenzaVelocita })
            grafico.UserInputProcessor.Disable();
        Pagina.PreviewMouseWheel += RotellaPagina;
        Loaded += (_, _) => Attacca(DataContext as ProfiliViewModel);
        Unloaded += (_, _) => Attacca(null);
        DataContextChanged += (_, e) => { if (IsLoaded) Attacca(e.NewValue as ProfiliViewModel); };
    }

    /// <summary>
    /// La rotella scorre la pagina, tranne sopra una tabella che può ancora scorrere per conto suo in quella direzione:
    /// così grafici e pagina non si muovono mai insieme.
    /// </summary>
    private void RotellaPagina(object sender, MouseWheelEventArgs e)
    {
        for (var o = e.OriginalSource as DependencyObject; o is not null && o != Pagina; o = Genitore(o))
        {
            if (o is ScrollViewer interno && interno.ScrollableHeight > 0)
            {
                bool puo = e.Delta > 0 ? interno.VerticalOffset > 0 : interno.VerticalOffset < interno.ScrollableHeight;
                if (puo) return;
            }
        }
        Pagina.ScrollToVerticalOffset(Pagina.VerticalOffset - e.Delta);
        e.Handled = true;
    }

    private static DependencyObject? Genitore(DependencyObject o) =>
        o is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(o) : LogicalTreeHelper.GetParent(o);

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
        plot.Axes.Title.Label.FontSize = 20;
        foreach (var asse in new ScottPlot.IAxis[] { plot.Axes.Bottom, plot.Axes.Left, plot.Axes.Right })
        {
            asse.Label.FontSize = 17;
            asse.TickLabelStyle.FontSize = 15;
        }
        plot.Legend.FontSize = 15;
    }

    private void Disegna(object? sender, DatiGraficoProfili dati)
    {
        var cv = GraficoCaricoVelocita.Plot;
        var fv = GraficoForzaVelocita.Plot;
        var cp = GraficoCaricoPotenza.Plot;
        var pv = GraficoPotenzaVelocita.Plot;
        cv.Clear();
        fv.Clear();
        cp.Clear();
        pv.Clear();
        AsseCaricoTotale.Applica(cv, double.NaN, 1);
        if (dati.Selezionato is { } p)
        {
            for (int i = dati.Precedenti.Count - 1; i >= 0; i--)
            {
                var vecchio = dati.Precedenti[i];
                Retta(cv, vecchio.CaricoVelocita, Grigi[i % Grigi.Length], Data(vecchio.Data));
            }
            var c = p.CaricoVelocita;
            AsseCaricoTotale.Applica(cv, AsseCaricoTotale.Corpo(dati.QuotaMassaCorporea, p.ForzaVelocita), dati.QuotaMassaCorporea);
            Retta(cv, c, Accento, Data(p.Data));
            var punti = cv.Add.Scatter(c.Punti.Select(x => x.VelocitaMs).ToArray(), c.Punti.Select(x => x.CaricoKg).ToArray());
            punti.LineWidth = 0;
            punti.MarkerSize = 10;
            punti.Color = Accento;
            var mvt = cv.Add.VerticalLine(c.MvtMs);
            mvt.Color = Rosso;
            mvt.LinePattern = ScottPlot.LinePattern.Dashed;
            var unoRm = cv.Add.HorizontalLine(c.UnoRmKg);
            unoRm.Color = Rosso;
            unoRm.LinePattern = ScottPlot.LinePattern.Dashed;
            double massimoV = Math.Max(c.A, c.Punti.Select(x => x.VelocitaMs).DefaultIfEmpty(0).Max());
            cv.Axes.SetLimits(0, massimoV * 1.1, 0, Math.Max(c.UnoRmKg, c.CaricoMaxKg) * 1.1);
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
                double peso = f.PesoCorporeoN(dati.QuotaMassaCorporea);
                if (double.IsFinite(peso))
                {
                    var linea = fv.Add.HorizontalLine(peso);
                    linea.Color = Grigi[0];
                    linea.LinePattern = ScottPlot.LinePattern.Dashed;
                    linea.LineWidth = 2;
                    linea.LegendText = GraficiReport.EtichettaPeso(f, dati.QuotaMassaCorporea, peso);
                    fv.Legend.Alignment = ScottPlot.Alignment.UpperRight;
                    fv.ShowLegend();
                }
                else fv.HideLegend();
                fv.Axes.SetLimits(0, f.V0Ms * 1.05, 0, GraficiReport.MassimoForza(f, peso) * 1.1);
                DisegnaPotenza(cp, pv, f);
            }
        }
        GraficoCaricoVelocita.Refresh();
        GraficoForzaVelocita.Refresh();
        GraficoCaricoPotenza.Refresh();
        GraficoPotenzaVelocita.Refresh();
    }

    /// <summary>Curve carico-potenza e potenza-velocità (§11) con i punti misurati e Pmax in rosso.</summary>
    private static void DisegnaPotenza(ScottPlot.Plot cp, ScottPlot.Plot pv, ProfiloForzaVelocita f)
    {
        var misurati = CurvePotenza.PuntiMisurati(f);
        double massimoP = Math.Max(f.PmaxW, misurati.Select(m => m.PotenzaW).DefaultIfEmpty(0).Max());

        var curvaCarico = CurvePotenza.CaricoPotenza(f);
        if (curvaCarico.Count > 0)
        {
            Curva(cp, curvaCarico.Select(x => x.X).ToArray(), curvaCarico.Select(x => x.PotenzaW).ToArray());
            Punti(cp, misurati.Select(m => m.CaricoKg).ToArray(), misurati.Select(m => m.PotenzaW).ToArray(), Accento, 10);
            if (double.IsFinite(f.CaricoOttimaleKg)) Punti(cp, [f.CaricoOttimaleKg], [f.PmaxW], Rosso, 14);
            cp.Axes.SetLimits(0, curvaCarico[^1].X * 1.05, 0, massimoP * 1.15);
        }

        var curvaVelocita = CurvePotenza.PotenzaVelocita(f);
        Curva(pv, curvaVelocita.Select(x => x.X).ToArray(), curvaVelocita.Select(x => x.PotenzaW).ToArray());
        Punti(pv, misurati.Select(m => m.VelocitaMs).ToArray(), misurati.Select(m => m.PotenzaW).ToArray(), Accento, 10);
        Punti(pv, [f.V0Ms / 2], [f.PmaxW], Rosso, 14);
        pv.Axes.SetLimits(0, f.V0Ms * 1.05, 0, massimoP * 1.15);
    }

    private static void Curva(ScottPlot.Plot plot, double[] x, double[] y)
    {
        var linea = plot.Add.Scatter(x, y);
        linea.MarkerSize = 0;
        linea.LineWidth = 2;
        linea.Color = Accento;
    }

    private static void Punti(ScottPlot.Plot plot, double[] x, double[] y, ScottPlot.Color colore, float dimensione)
    {
        var punti = plot.Add.Scatter(x, y);
        punti.LineWidth = 0;
        punti.MarkerSize = dimensione;
        punti.Color = colore;
    }

    /// <summary>Retta carico-velocità (velocità in X, carico in Y) da carico 0 all'1RM, con la data in legenda.</summary>
    private static void Retta(ScottPlot.Plot plot, ProfiloCaricoVelocita c, ScottPlot.Color colore, string etichetta)
    {
        var linea = plot.Add.Line(c.A, 0, c.VelocitaPrevista(c.UnoRmKg), c.UnoRmKg);
        linea.Color = colore;
        linea.LineWidth = 2;
        linea.LegendText = etichetta;
    }

    private static string Data(DateTime d) => d.ToString("dd/MM/yyyy", CultureInfo.CurrentCulture);
}
