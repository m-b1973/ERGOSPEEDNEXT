using System.Globalization;
using ErgoSpeed.Analysis.Profili;
using ScottPlot;

namespace ErgoSpeed.Reports;

/// <summary>
/// Asse destro del grafico carico-velocità: lo stesso carico dell'asse sinistro più la parte di peso corporeo che
/// l'esercizio fa spostare (quota × massa corporea). Si riallinea all'asse sinistro prima di ogni disegno, anche dopo uno zoom.
/// </summary>
public sealed class AsseCaricoTotale(double corpoKg) : IAxisRule
{
    public double CorpoKg { get; } = corpoKg;

    public void Apply(RenderPack rp, bool beforeLayout)
    {
        var sinistro = rp.Plot.Axes.Left.Range;
        rp.Plot.Axes.Right.Range.Set(sinistro.Min + CorpoKg, sinistro.Max + CorpoKg);
    }

    /// <summary>Kg di corpo da sommare al carico, NaN se l'esercizio non ne conta (quota 0) o la massa non è nota.</summary>
    public static double Corpo(double quotaMassaCorporea, ProfiloForzaVelocita? fv) =>
        quotaMassaCorporea > 0 && fv is { MassaCorporeaKg: > 0 } ? quotaMassaCorporea * fv.MassaCorporeaKg : double.NaN;

    /// <summary>Titolo dell'asse destro: «Corpo + carico (kg)», o «50% corpo + carico (kg)» con quota parziale.</summary>
    public static string Titolo(double quotaMassaCorporea) =>
        quotaMassaCorporea < 1
            ? $"{(quotaMassaCorporea * 100).ToString("0", CultureInfo.GetCultureInfo("it-IT"))}% corpo + carico (kg)"
            : "Corpo + carico (kg)";

    /// <summary>Testo da mettere dopo un carico, es. « (147,4 kg con il corpo)»; vuoto se il corpo non conta.</summary>
    public static string ConCorpo(double caricoKg, double quotaMassaCorporea, ProfiloForzaVelocita? fv)
    {
        double corpo = Corpo(quotaMassaCorporea, fv);
        if (!double.IsFinite(corpo) || !double.IsFinite(caricoKg)) return "";
        string chi = quotaMassaCorporea < 1
            ? $"con il {(quotaMassaCorporea * 100).ToString("0", CultureInfo.GetCultureInfo("it-IT"))}% del corpo"
            : "con il corpo";
        return $" ({FormatoReport.Kg(caricoKg + corpo)} {chi})";
    }

    /// <summary>Mette (o toglie, se corpoKg è NaN) l'asse destro; il grafico può essere ridisegnato più volte.</summary>
    public static void Applica(Plot plot, double corpoKg, double quotaMassaCorporea)
    {
        plot.Axes.Rules.RemoveAll(r => r is AsseCaricoTotale);
        if (double.IsFinite(corpoKg))
        {
            plot.Axes.Rules.Add(new AsseCaricoTotale(corpoKg));
            plot.Axes.Right.Label.Text = Titolo(quotaMassaCorporea);
            plot.Axes.Right.IsVisible = true;
        }
        else
        {
            plot.Axes.Right.Label.Text = "";
        }
    }
}
