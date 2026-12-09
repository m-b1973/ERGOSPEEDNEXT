using System.Globalization;
using ErgoSpeed.Analysis.Profili;
using ScottPlot;

namespace ErgoSpeed.Reports;

/// <summary>Grafici dei report come PNG a sfondo chiaro, adatti alla stampa; testi grandi perché l'immagine si rimpicciolisce.</summary>
public static class GraficiReport
{
    private static readonly Color Blu = Color.FromHex("#2D9CDB");
    private static readonly Color Arancione = Color.FromHex("#F2994A");
    private static readonly Color Grigio = Color.FromHex("#B0B4B9");
    private static readonly Color Rosso = Color.FromHex("#EB5757");

    /// <summary>Per ogni ripetizione: metrica della salita (blu) e velocità media della discesa (arancione); escluse grigie.</summary>
    public static byte[] Ripetizioni(SerieReport serie, int larghezza = 1000, int altezza = 320)
    {
        var plot = Nuovo("Salita (blu) e discesa (arancione) per ripetizione", "Ripetizione", "m/s");
        var elenco = serie.Serie.Ripetizioni;
        var barre = new List<Bar>();
        var tacche = new ScottPlot.TickGenerators.NumericManual();
        double massimo = 0;
        for (int i = 0; i < elenco.Count; i++)
        {
            var r = elenco[i];
            tacche.AddMajor(i + 1, r.Misure.Numero.ToString(CultureInfo.InvariantCulture));
            double salita = r.Misure.Valore(serie.Serie.Metrica);
            double discesa = r.Misure.Eccentrica?.VelocitaMediaMs ?? double.NaN;
            if (double.IsFinite(salita))
            {
                barre.Add(new Bar { Position = i + 1 - 0.2, Value = salita, Size = 0.38, FillColor = r.Esclusa ? Grigio : Blu });
                massimo = Math.Max(massimo, salita);
            }
            if (double.IsFinite(discesa))
            {
                barre.Add(new Bar { Position = i + 1 + 0.2, Value = discesa, Size = 0.38, FillColor = r.Esclusa ? Grigio : Arancione });
                massimo = Math.Max(massimo, discesa);
            }
        }
        if (barre.Count > 0) plot.Add.Bars(barre);
        plot.Axes.Bottom.TickGenerator = tacche;
        plot.Axes.SetLimits(0.4, elenco.Count + 0.6, 0, massimo * 1.15 + 0.05);
        return Png(plot, larghezza, altezza);
    }

    public static byte[] CaricoVelocita(ProfiloCaricoVelocita c, int larghezza = 480, int altezza = 360)
    {
        var plot = Nuovo("Carico-velocità", "Carico (kg)", "Velocità (m/s)");
        var retta = plot.Add.Line(0, c.A, c.UnoRmKg, c.VelocitaPrevista(c.UnoRmKg));
        retta.Color = Blu;
        retta.LineWidth = 2;
        Punti(plot, c.Punti.Select(p => p.CaricoKg), c.Punti.Select(p => p.VelocitaMs), Blu, 9);
        var mvt = plot.Add.HorizontalLine(c.MvtMs);
        mvt.Color = Rosso;
        mvt.LinePattern = LinePattern.Dashed;
        var unoRm = plot.Add.VerticalLine(c.UnoRmKg);
        unoRm.Color = Rosso;
        unoRm.LinePattern = LinePattern.Dashed;
        double massimoV = Math.Max(c.A, c.Punti.Select(p => p.VelocitaMs).DefaultIfEmpty(0).Max());
        plot.Axes.SetLimits(0, c.UnoRmKg * 1.1, 0, massimoV * 1.1);
        return Png(plot, larghezza, altezza);
    }

    public static byte[] ForzaVelocita(ProfiloForzaVelocita f, int larghezza = 480, int altezza = 360)
    {
        var plot = Nuovo("Forza-velocità", "Velocità (m/s)", "Forza (N)");
        var retta = plot.Add.Line(0, f.F0N, f.V0Ms, 0);
        retta.Color = Blu;
        retta.LineWidth = 2;
        Punti(plot, f.Punti.Select(p => p.VelocitaMs), f.Punti.Select(p => p.ForzaN), Blu, 9);
        plot.Axes.SetLimits(0, f.V0Ms * 1.05, 0, f.F0N * 1.1);
        return Png(plot, larghezza, altezza);
    }

    /// <summary>Curva carico-potenza (§11) con i punti misurati; Pmax in rosso solo se il carico ottimale è ≥ 0.</summary>
    public static byte[] CaricoPotenza(ProfiloForzaVelocita f, int larghezza = 480, int altezza = 360)
    {
        var plot = Nuovo("Carico-potenza", "Carico (kg)", "Potenza (W)");
        var curva = CurvePotenza.CaricoPotenza(f);
        var misurati = CurvePotenza.PuntiMisurati(f);
        if (curva.Count > 0)
        {
            Curva(plot, curva.Select(p => p.X), curva.Select(p => p.PotenzaW));
            Punti(plot, misurati.Select(m => m.CaricoKg), misurati.Select(m => m.PotenzaW), Blu, 9);
            if (double.IsFinite(f.CaricoOttimaleKg) && f.CaricoOttimaleKg >= 0)
                Punti(plot, [f.CaricoOttimaleKg], [f.PmaxW], Rosso, 13);
            plot.Axes.SetLimits(0, curva[^1].X * 1.05, 0, MassimoPotenza(f, misurati) * 1.15);
        }
        return Png(plot, larghezza, altezza);
    }

    public static byte[] PotenzaVelocita(ProfiloForzaVelocita f, int larghezza = 480, int altezza = 360)
    {
        var plot = Nuovo("Potenza-velocità", "Velocità (m/s)", "Potenza (W)");
        var curva = CurvePotenza.PotenzaVelocita(f);
        var misurati = CurvePotenza.PuntiMisurati(f);
        Curva(plot, curva.Select(p => p.X), curva.Select(p => p.PotenzaW));
        Punti(plot, misurati.Select(m => m.VelocitaMs), misurati.Select(m => m.PotenzaW), Blu, 9);
        Punti(plot, [f.V0Ms / 2], [f.PmaxW], Rosso, 13);
        plot.Axes.SetLimits(0, f.V0Ms * 1.05, 0, MassimoPotenza(f, misurati) * 1.15);
        return Png(plot, larghezza, altezza);
    }

    /// <summary>Valore nel tempo (date sull'asse orizzontale); i NaN si saltano.</summary>
    public static byte[] Andamento(string titolo, string asseY, IReadOnlyList<(DateTime Data, double Valore)> punti,
        int larghezza = 900, int altezza = 300)
    {
        var plot = Nuovo(titolo, "", asseY);
        var validi = punti.Where(p => double.IsFinite(p.Valore)).ToList();
        if (validi.Count > 0)
        {
            var linea = plot.Add.Scatter(validi.Select(p => p.Data.ToOADate()).ToArray(), validi.Select(p => p.Valore).ToArray());
            linea.Color = Blu;
            linea.LineWidth = 2;
            linea.MarkerSize = 9;
        }
        plot.Axes.DateTimeTicksBottom();
        return Png(plot, larghezza, altezza);
    }

    private static double MassimoPotenza(ProfiloForzaVelocita f, IReadOnlyList<PuntoPotenzaMisurato> misurati) =>
        Math.Max(f.PmaxW, misurati.Select(m => m.PotenzaW).DefaultIfEmpty(0).Max());

    private static Plot Nuovo(string titolo, string asseX, string asseY)
    {
        var plot = new Plot();
        plot.Title(titolo);
        plot.XLabel(asseX);
        plot.YLabel(asseY);
        plot.Axes.Title.Label.FontSize = 20;
        plot.Axes.Bottom.Label.FontSize = 17;
        plot.Axes.Left.Label.FontSize = 17;
        plot.Axes.Bottom.TickLabelStyle.FontSize = 15;
        plot.Axes.Left.TickLabelStyle.FontSize = 15;
        return plot;
    }

    private static void Curva(Plot plot, IEnumerable<double> x, IEnumerable<double> y)
    {
        var linea = plot.Add.Scatter(x.ToArray(), y.ToArray());
        linea.MarkerSize = 0;
        linea.LineWidth = 2;
        linea.Color = Blu;
    }

    private static void Punti(Plot plot, IEnumerable<double> x, IEnumerable<double> y, Color colore, float dimensione)
    {
        double[] xs = x.ToArray(), ys = y.ToArray();
        if (xs.Length == 0) return;
        var punti = plot.Add.Scatter(xs, ys);
        punti.LineWidth = 0;
        punti.MarkerSize = dimensione;
        punti.Color = colore;
    }

    private static byte[] Png(Plot plot, int larghezza, int altezza) => plot.GetImageBytes(larghezza, altezza, ImageFormat.Png);
}
