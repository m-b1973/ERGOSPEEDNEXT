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

    /// <summary>
    /// Velocità sull'asse orizzontale, carico extra a sinistra e corpo + carico a destra (se corpoKg è un numero);
    /// retta piena dal carico 0 all'1RM, tratteggiata dall'1RM fino a velocità 0 (L0); 1RM in rosso.
    /// </summary>
    public static byte[] CaricoVelocita(ProfiloCaricoVelocita c, double corpoKg = double.NaN, double quotaMassaCorporea = 1,
        int larghezza = 480, int altezza = 360)
    {
        var plot = Nuovo("Carico-velocità", "Velocità (m/s)", "Carico extra (kg)");
        plot.Axes.Right.Label.FontSize = 17;
        plot.Axes.Right.TickLabelStyle.FontSize = 15;
        AsseCaricoTotale.Applica(plot, corpoKg, quotaMassaCorporea);
        Punti(plot, c.Punti.Select(p => p.VelocitaMs), c.Punti.Select(p => p.CaricoKg), Blu, 9);
        RettaCaricoVelocita(plot, c, Blu, Rosso, 13);
        plot.Legend.FontSize = 14;
        plot.Legend.Alignment = Alignment.UpperRight;
        plot.ShowLegend();
        // un po' di margine a sinistra perché il punto di L0 (a velocità 0) non resti tagliato dal bordo
        plot.Axes.SetLimits(-MassimoVelocita(c) * 0.03, MassimoVelocita(c) * 1.1, 0, MassimoCarico(c) * 1.1);
        return Png(plot, larghezza, altezza);
    }

    /// <summary>
    /// Retta carico-velocità (velocità in X, carico in Y): piena dal carico 0 all'1RM, tratteggiata dall'1RM a velocità 0
    /// (estrapolazione), con il punto dell'1RM e quello di L0 e le loro scritte in legenda. Usata anche dall'app.
    /// </summary>
    public static void RettaCaricoVelocita(Plot plot, ProfiloCaricoVelocita c, Color colore, Color coloreUnoRm, float punto)
    {
        double vUnoRm = c.VelocitaPrevista(c.UnoRmKg);
        var misurata = plot.Add.Line(c.A, 0, vUnoRm, c.UnoRmKg);
        misurata.Color = colore;
        misurata.LineWidth = 2;
        double l0 = c.L0Kg;
        if (double.IsFinite(l0) && vUnoRm > 0)
        {
            var estrapolata = plot.Add.Line(vUnoRm, c.UnoRmKg, 0, l0);
            estrapolata.Color = colore;
            estrapolata.LineWidth = 2;
            estrapolata.LinePattern = LinePattern.Dashed;
            var puntoL0 = plot.Add.Scatter(new[] { 0.0 }, new[] { l0 });
            puntoL0.LineWidth = 0;
            puntoL0.MarkerSize = punto;
            puntoL0.MarkerShape = MarkerShape.OpenCircle;
            puntoL0.Color = colore;
            puntoL0.LegendText = EtichettaL0(c);
        }
        var puntoUnoRm = plot.Add.Scatter(new[] { vUnoRm }, new[] { c.UnoRmKg });
        puntoUnoRm.LineWidth = 0;
        puntoUnoRm.MarkerSize = punto;
        puntoUnoRm.Color = coloreUnoRm;
        puntoUnoRm.LegendText = EtichettaUnoRm(c);
    }

    /// <summary>«1RM 88,6 kg a 0,30 m/s (MVT)».</summary>
    public static string EtichettaUnoRm(ProfiloCaricoVelocita c) =>
        $"1RM {FormatoReport.Kg(c.UnoRmKg)} a {FormatoReport.Num(c.MvtMs, "0.00")} m/s (MVT)";

    /// <summary>«L0 ≈ 126 kg (teorico, a velocità 0)».</summary>
    public static string EtichettaL0(ProfiloCaricoVelocita c) =>
        $"L0 ≈ {FormatoReport.Num(c.L0Kg, "0")} kg (teorico, a velocità 0)";

    /// <summary>Carico più alto da mostrare: L0, 1RM o carico provato.</summary>
    public static double MassimoCarico(ProfiloCaricoVelocita c) =>
        new[] { c.L0Kg, c.UnoRmKg, c.CaricoMaxKg }.Where(double.IsFinite).DefaultIfEmpty(1).Max();

    /// <summary>Velocità più alta da mostrare: intercetta (carico 0) o punto misurato.</summary>
    public static double MassimoVelocita(ProfiloCaricoVelocita c) =>
        Math.Max(c.A, c.Punti.Select(p => p.VelocitaMs).DefaultIfEmpty(0).Max());

    /// <summary>Retta forza-velocità con i punti; linea tratteggiata grigia al peso corporeo compreso nella forza (se la quota è > 0).</summary>
    public static byte[] ForzaVelocita(ProfiloForzaVelocita f, double quotaMassaCorporea = 0, int larghezza = 480, int altezza = 360)
    {
        var plot = Nuovo("Forza-velocità", "Velocità (m/s)", "Forza (N)");
        var retta = plot.Add.Line(0, f.F0N, f.V0Ms, 0);
        retta.Color = Blu;
        retta.LineWidth = 2;
        Punti(plot, f.Punti.Select(p => p.VelocitaMs), f.Punti.Select(p => p.ForzaN), Blu, 9);
        double peso = f.PesoCorporeoN(quotaMassaCorporea);
        if (double.IsFinite(peso))
        {
            var linea = plot.Add.HorizontalLine(peso);
            linea.Color = Color.FromHex("#5F6368");
            linea.LinePattern = LinePattern.Dashed;
            linea.LineWidth = 2;
            linea.LegendText = EtichettaPeso(f, quotaMassaCorporea, peso);
            plot.Legend.FontSize = 14;
            plot.Legend.Alignment = Alignment.UpperRight;
            plot.ShowLegend();
        }
        plot.Axes.SetLimits(0, f.V0Ms * 1.05, 0, MassimoForza(f, peso) * 1.1);
        return Png(plot, larghezza, altezza);
    }

    /// <summary>Testo della linea del peso corporeo, es. «Peso corporeo 77 kg (755 N)».</summary>
    public static string EtichettaPeso(ProfiloForzaVelocita f, double quotaMassaCorporea, double pesoN)
    {
        var it = CultureInfo.GetCultureInfo("it-IT");
        string quota = quotaMassaCorporea < 1 ? $" × {(quotaMassaCorporea * 100).ToString("0", it)}%" : "";
        return $"Peso corporeo {f.MassaCorporeaKg.ToString("0.#", it)} kg{quota} ({pesoN.ToString("0", it)} N)";
    }

    /// <summary>Il più alto tra F0, punti misurati e peso corporeo, così nessuno resta fuori dal grafico.</summary>
    public static double MassimoForza(ProfiloForzaVelocita f, double pesoN) =>
        new[] { f.F0N, double.IsFinite(pesoN) ? pesoN : 0 }
            .Concat(f.Punti.Select(p => p.ForzaN)).Where(double.IsFinite).DefaultIfEmpty(0).Max();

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
