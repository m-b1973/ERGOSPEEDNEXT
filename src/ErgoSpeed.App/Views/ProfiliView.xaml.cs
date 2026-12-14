using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.App.ViewModels;
using ErgoSpeed.Data;
using ErgoSpeed.Reports;

namespace ErgoSpeed.App.Views;

public partial class ProfiliView : UserControl
{
    private static readonly ScottPlot.Color Accento = ScottPlot.Color.FromHex("#2D9CDB");
    private static readonly ScottPlot.Color Rosso = ScottPlot.Color.FromHex("#EB5757");
    private static readonly ScottPlot.Color Arancione = ScottPlot.Color.FromHex("#F2994A");
    private static readonly ScottPlot.Color[] Grigi =
        [ScottPlot.Color.FromHex("#9AA0A6"), ScottPlot.Color.FromHex("#7A8088"), ScottPlot.Color.FromHex("#5F6368"),
         ScottPlot.Color.FromHex("#4A4E54")];

    private ProfiliViewModel? _vm;
    private readonly SuggerimentoGrafico _sSintesi, _sCv, _sFv, _sCp, _sPv;

    public ProfiliView()
    {
        InitializeComponent();
        Stile(GraficoSintesi.Plot, "Sintesi: carico e potenza alla stessa velocità", "Velocità (m/s)", "Corpo + carico (kg)");
        GraficoSintesi.Plot.Axes.Right.Label.Text = "Potenza (W)";
        Stile(GraficoCaricoVelocita.Plot, "Carico-velocità", "Velocità (m/s)", "Carico extra (kg)");
        Stile(GraficoForzaVelocita.Plot, "Forza-velocità", "Velocità (m/s)", "Forza (N)");
        Stile(GraficoCaricoPotenza.Plot, "Carico-potenza", "Corpo + carico (kg)", "Potenza (W)");
        Stile(GraficoPotenzaVelocita.Plot, "Potenza-velocità", "Velocità (m/s)", "Potenza (W)");
        // grafici fermi (niente zoom o trascinamento): la rotella deve far scorrere la pagina, non il grafico
        foreach (var grafico in new[] { GraficoSintesi, GraficoCaricoVelocita, GraficoForzaVelocita, GraficoCaricoPotenza, GraficoPotenzaVelocita })
            grafico.UserInputProcessor.Disable();
        _sSintesi = new SuggerimentoGrafico(GraficoSintesi);
        _sCv = new SuggerimentoGrafico(GraficoCaricoVelocita);
        _sFv = new SuggerimentoGrafico(GraficoForzaVelocita);
        _sCp = new SuggerimentoGrafico(GraficoCaricoPotenza);
        _sPv = new SuggerimentoGrafico(GraficoPotenzaVelocita);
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
        var grafici = new[] { GraficoSintesi, GraficoCaricoVelocita, GraficoForzaVelocita, GraficoCaricoPotenza, GraficoPotenzaVelocita };
        foreach (var g in grafici) g.Plot.Clear();
        AsseCaricoTotale.Applica(GraficoCaricoVelocita.Plot, double.NaN, 1);
        var senza = new[] { _sSintesi, _sCv, _sFv, _sCp, _sPv };
        if (dati.Selezionato is { } p)
        {
            DisegnaCaricoVelocita(dati, p);
            if (p.ForzaVelocita is { } f)
            {
                double corpo = AsseCaricoTotale.Corpo(dati.QuotaMassaCorporea, f);
                var testi = new TestiProfilo(f, dati.QuotaMassaCorporea);
                DisegnaForzaVelocita(f, dati.QuotaMassaCorporea, testi);
                DisegnaPotenza(f, corpo, dati.QuotaMassaCorporea, testi);
                DisegnaSintesi(f, corpo, dati.QuotaMassaCorporea, testi);
                senza = [];
            }
            else senza = [_sSintesi, _sFv, _sCp, _sPv];
        }
        foreach (var s in senza) s.Ricomincia(null);
        // senza profilo forza-velocità i grafici di forza e potenza resterebbero vuoti: si nascondono
        var visibile = dati.Selezionato?.ForzaVelocita is null ? Visibility.Collapsed : Visibility.Visible;
        foreach (var g in new[] { GraficoSintesi, GraficoForzaVelocita, GraficoCaricoPotenza, GraficoPotenzaVelocita })
            g.Visibility = visibile;
        foreach (var g in grafici) g.Refresh();
    }

    private void DisegnaCaricoVelocita(DatiGraficoProfili dati, ProfiloSalvato p)
    {
        var cv = GraficoCaricoVelocita.Plot;
        for (int i = dati.Precedenti.Count - 1; i >= 0; i--)
        {
            var vecchio = dati.Precedenti[i];
            Retta(cv, vecchio.CaricoVelocita, Grigi[i % Grigi.Length], Data(vecchio.Data));
        }
        var c = p.CaricoVelocita;
        double corpo = AsseCaricoTotale.Corpo(dati.QuotaMassaCorporea, p.ForzaVelocita);
        AsseCaricoTotale.Applica(cv, corpo, dati.QuotaMassaCorporea);
        var punti = cv.Add.Scatter(c.Punti.Select(x => x.VelocitaMs).ToArray(), c.Punti.Select(x => x.CaricoKg).ToArray());
        punti.LineWidth = 0;
        punti.MarkerSize = 10;
        punti.Color = Accento;
        punti.LegendText = Data(p.Data);
        GraficiReport.RettaCaricoVelocita(cv, c, Accento, Rosso, 14);
        cv.Axes.SetLimits(-GraficiReport.MassimoVelocita(c) * 0.03, GraficiReport.MassimoVelocita(c) * 1.1, 0,
            Math.Max(GraficiReport.MassimoCarico(c), dati.Precedenti.Select(v => GraficiReport.MassimoCarico(v.CaricoVelocita))
                .DefaultIfEmpty(0).Max()) * 1.1);
        cv.Legend.Alignment = ScottPlot.Alignment.UpperRight;
        cv.ShowLegend();

        string Carico(double kg) => $"{Formato.Kg(kg)}{AsseCaricoTotale.ConCorpo(kg, dati.QuotaMassaCorporea, p.ForzaVelocita)}";
        double vUnoRm = c.VelocitaPrevista(c.UnoRmKg);
        _sCv.Ricomincia(v =>
        {
            if (v < 0 || v > c.A) return null;
            double kg = (v - c.A) / c.B;
            string testo = $"Velocità {Formato.Num(v, "0.00")} m/s\nCarico extra previsto {Carico(kg)}\n" +
                           $"{Formato.Num(kg / c.UnoRmKg * 100, "0")}% dell'1RM";
            return v < vUnoRm ? testo + "\nSotto la MVT: oltre l'1RM, solo teorico" : testo;
        });
        foreach (var x in c.Punti)
            _sCv.Punto(x.VelocitaMs, x.CaricoKg, $"Misurato\nCarico extra {Carico(x.CaricoKg)}\nVelocità {Formato.Num(x.VelocitaMs, "0.00")} m/s");
        _sCv.Punto(vUnoRm, c.UnoRmKg, $"1RM stimato {Carico(c.UnoRmKg)}\nalla MVT di {Formato.Num(c.MvtMs, "0.00")} m/s");
        if (double.IsFinite(c.L0Kg))
            _sCv.Punto(0, c.L0Kg, $"L0 ≈ {Carico(Math.Round(c.L0Kg))}\nCarico massimo teorico a velocità 0 (isometria)");
    }

    private void DisegnaForzaVelocita(ProfiloForzaVelocita f, double quota, TestiProfilo testi)
    {
        var fv = GraficoForzaVelocita.Plot;
        var retta = fv.Add.Line(0, f.F0N, f.V0Ms, 0);
        retta.Color = Accento;
        retta.LineWidth = 2;
        Punti(fv, f.Punti.Select(x => x.VelocitaMs).ToArray(), f.Punti.Select(x => x.ForzaN).ToArray(), Accento, 10);
        double peso = f.PesoCorporeoN(quota);
        if (double.IsFinite(peso))
        {
            var linea = fv.Add.HorizontalLine(peso);
            linea.Color = Grigi[0];
            linea.LinePattern = ScottPlot.LinePattern.Dashed;
            linea.LineWidth = 2;
            linea.LegendText = GraficiReport.EtichettaPeso(f, quota, peso);
            fv.Legend.Alignment = ScottPlot.Alignment.UpperRight;
            fv.ShowLegend();
        }
        else fv.HideLegend();
        fv.Axes.SetLimits(0, f.V0Ms * 1.05, 0, GraficiReport.MassimoForza(f, peso) * 1.1);

        _sFv.Ricomincia(v => v < 0 || v > f.V0Ms ? null :
            $"Velocità {Formato.Num(v, "0.00")} m/s\nForza prevista {Formato.Num(CurvePotenza.Forza(f, v), "0")} N" +
            (v > CurvePotenza.VelocitaSoloCorpo(f) ? "\nPiù veloce che con il solo corpo: solo teorico" : ""));
        foreach (var x in f.Punti) _sFv.Punto(x.VelocitaMs, x.ForzaN, testi.Misurato(x));
        _sFv.Punto(0, f.F0N, $"F0 {Formato.Num(f.F0N, "0")} N ({Formato.Num(f.F0NKg, "0.0")} N/kg)\nForza massima teorica a velocità 0");
        _sFv.Punto(f.V0Ms, 0, $"V0 {Formato.Num(f.V0Ms, "0.00")} m/s\nVelocità massima teorica senza forza");
    }

    /// <summary>Curve carico-potenza (corpo + carico) e potenza-velocità (fino al solo corpo) con i punti misurati.</summary>
    private void DisegnaPotenza(ProfiloForzaVelocita f, double corpoKg, double quota, TestiProfilo testi)
    {
        var cp = GraficoCaricoPotenza.Plot;
        var pv = GraficoPotenzaVelocita.Plot;
        double corpo = double.IsFinite(corpoKg) ? corpoKg : 0;
        cp.XLabel(GraficiReport.TitoloCarico(corpoKg, quota));
        var misurati = CurvePotenza.PuntiMisurati(f);
        double massimoP = GraficiReport.MassimoPotenza(f, misurati);

        var curvaCarico = CurvePotenza.CaricoPotenza(f);
        if (curvaCarico.Count > 0)
        {
            Curva(cp, curvaCarico.Select(x => x.X + corpo).ToArray(), curvaCarico.Select(x => x.PotenzaW).ToArray());
            Punti(cp, misurati.Select(m => m.CaricoKg + corpo).ToArray(), misurati.Select(m => m.PotenzaW).ToArray(), Accento, 10);
            if (f.CaricoOttimaleKg >= 0) Punti(cp, [f.CaricoOttimaleKg + corpo], [f.PmaxW], Rosso, 14);
            cp.Axes.SetLimits(corpo * 0.95, (curvaCarico[^1].X + corpo) * 1.03, 0, massimoP * 1.15);
        }
        _sCp.Ricomincia(CurvePotenza.RettaCarico(f) is not { } retta || curvaCarico.Count == 0 ? null : x =>
        {
            double extra = x - corpo;
            if (extra < 0 || extra > curvaCarico[^1].X) return null;
            double v = retta.Intercetta + retta.Pendenza * extra;
            return $"{testi.Carico(extra)}\nVelocità prevista {Formato.Num(v, "0.00")} m/s\n" +
                   $"Potenza {Formato.Num(CurvePotenza.Potenza(f, v), "0")} W";
        });
        foreach (var m in misurati) _sCp.Punto(m.CaricoKg + corpo, m.PotenzaW, testi.Misurato(m));
        if (f.CaricoOttimaleKg >= 0)
            _sCp.Punto(f.CaricoOttimaleKg + corpo, f.PmaxW,
                $"Potenza massima {Formato.Num(f.PmaxW, "0")} W\nal carico ottimale: {testi.Carico(f.CaricoOttimaleKg)}");

        var curvaVelocita = CurvePotenza.PotenzaVelocita(f);
        Curva(pv, curvaVelocita.Select(x => x.X).ToArray(), curvaVelocita.Select(x => x.PotenzaW).ToArray());
        Punti(pv, misurati.Select(m => m.VelocitaMs).ToArray(), misurati.Select(m => m.PotenzaW).ToArray(), Accento, 10);
        var massimo = CurvePotenza.MassimoRaggiungibile(f);
        Punti(pv, [massimo.VelocitaMs], [massimo.PotenzaW], Rosso, 14);
        pv.Axes.SetLimits(0, GraficiReport.MassimoVelocitaPotenza(f) * 1.05, 0, massimoP * 1.15);
        double vCorpo = CurvePotenza.VelocitaSoloCorpo(f);
        _sPv.Ricomincia(v => v < 0 || v > vCorpo ? null : testi.AllaVelocita(v));
        foreach (var m in misurati) _sPv.Punto(m.VelocitaMs, m.PotenzaW, testi.Misurato(m));
        _sPv.Punto(massimo.VelocitaMs, massimo.PotenzaW, massimo.Teorica
            ? $"Pmax {Formato.Num(massimo.PotenzaW, "0")} W a {Formato.Num(massimo.VelocitaMs, "0.00")} m/s"
            : $"Potenza più alta raggiungibile {Formato.Num(massimo.PotenzaW, "0")} W\ncon il solo corpo, a " +
              $"{Formato.Num(massimo.VelocitaMs, "0.00")} m/s\n(Pmax teorica {Formato.Num(f.PmaxW, "0")} W servirebbe a " +
              $"{Formato.Num(f.V0Ms / 2, "0.00")} m/s)");
    }

    /// <summary>Grafico di sintesi: carico (asse sinistro) e potenza (asse destro) alla stessa velocità.</summary>
    private void DisegnaSintesi(ProfiloForzaVelocita f, double corpoKg, double quota, TestiProfilo testi)
    {
        var plot = GraficoSintesi.Plot;
        double corpo = double.IsFinite(corpoKg) ? corpoKg : 0;
        plot.YLabel(GraficiReport.TitoloCarico(corpoKg, quota));
        GraficiReport.DisegnaSintesi(plot, f, corpoKg, Accento, Arancione, 10);
        plot.Legend.Alignment = ScottPlot.Alignment.LowerCenter;
        plot.ShowLegend();
        double vCorpo = CurvePotenza.VelocitaSoloCorpo(f);
        _sSintesi.Ricomincia(v => v < 0 || v > vCorpo ? null : testi.AllaVelocita(v));
        foreach (var m in CurvePotenza.PuntiMisurati(f))
        {
            _sSintesi.Punto(m.VelocitaMs, m.CaricoKg + corpo, testi.Misurato(m));
            _sSintesi.Punto(m.VelocitaMs, m.PotenzaW, testi.Misurato(m), plot.Axes.Right);
        }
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

    /// <summary>Testi dei suggerimenti che dipendono dal profilo forza-velocità (carico con il corpo, dati a una velocità).</summary>
    private sealed class TestiProfilo(ProfiloForzaVelocita f, double quota)
    {
        private readonly RisultatoRegressione? _retta = CurvePotenza.RettaCarico(f);

        /// <summary>«Carico extra 60 kg (137 kg con il corpo)».</summary>
        public string Carico(double extraKg) => $"Carico extra {Formato.Kg(extraKg)}{AsseCaricoTotale.ConCorpo(extraKg, quota, f)}";

        /// <summary>Dati previsti a una velocità: carico, forza, potenza.</summary>
        public string AllaVelocita(double v)
        {
            string carico = _retta is { } r ? Carico((v - r.Intercetta) / r.Pendenza) + "\n" : "";
            return $"Velocità {Formato.Num(v, "0.00")} m/s\n{carico}Forza {Formato.Num(CurvePotenza.Forza(f, v), "0")} N\n" +
                   $"Potenza {Formato.Num(CurvePotenza.Potenza(f, v), "0")} W" +
                   (v < 0.02 ? "\nVelocità 0: carico massimo teorico (isometria)" : "");
        }

        public string Misurato(PuntoForzaVelocita p) => Misurato(p.CaricoKg, p.VelocitaMs, p.ForzaN * p.VelocitaMs, p.ForzaN);

        public string Misurato(PuntoPotenzaMisurato m) => Misurato(m.CaricoKg, m.VelocitaMs, m.PotenzaW, m.PotenzaW / m.VelocitaMs);

        private string Misurato(double caricoKg, double v, double potenza, double forza) =>
            $"Misurato\n{Carico(caricoKg)}\nMPV {Formato.Num(v, "0.00")} m/s\nForza media {Formato.Num(forza, "0")} N\n" +
            $"Potenza media {Formato.Num(potenza, "0")} W";
    }
}
