using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Reports;

namespace ErgoSpeed.Tests;

public class AsseCaricoTotaleTest
{
    private static ProfiloForzaVelocita Fv(double massa = 77) =>
        new(1400, 3, 1000, -400, 0.9, massa, 40, [new PuntoForzaVelocita(10, 1300, 1.2)]);

    [Fact]
    public void Corpo_QuotaPerMassa_NaNSenzaQuotaOProfiloFv()
    {
        Assert.Equal(77, AsseCaricoTotale.Corpo(1, Fv()));
        Assert.Equal(38.5, AsseCaricoTotale.Corpo(0.5, Fv()));
        Assert.True(double.IsNaN(AsseCaricoTotale.Corpo(0, Fv())));
        Assert.True(double.IsNaN(AsseCaricoTotale.Corpo(1, null)));
    }

    [Fact]
    public void ConCorpo_TestoDopoIlCarico()
    {
        Assert.Equal(" (147,4 kg con il corpo)", AsseCaricoTotale.ConCorpo(70.4, 1, Fv()));
        Assert.Equal(" (108,9 kg con il 50% del corpo)", AsseCaricoTotale.ConCorpo(70.4, 0.5, Fv()));
        Assert.Equal("", AsseCaricoTotale.ConCorpo(70.4, 0, Fv()));
        Assert.Equal("", AsseCaricoTotale.ConCorpo(70.4, 1, null));
    }

    [Fact]
    public void Titolo_ConQuotaParziale()
    {
        Assert.Equal("Corpo + carico (kg)", AsseCaricoTotale.Titolo(1));
        Assert.Equal("50% corpo + carico (kg)", AsseCaricoTotale.Titolo(0.5));
    }

    [Fact]
    public void Applica_AsseDestroSpostatoDelCorpo_SenzaDoppioni()
    {
        var plot = new ScottPlot.Plot();
        AsseCaricoTotale.Applica(plot, 77, 1);
        AsseCaricoTotale.Applica(plot, 77, 1);
        plot.Axes.SetLimitsY(0, 80);
        plot.GetImageBytes(300, 200, ScottPlot.ImageFormat.Png);

        Assert.Single(plot.Axes.Rules.OfType<AsseCaricoTotale>());
        Assert.Equal(77, plot.Axes.Right.Range.Min, 6);
        Assert.Equal(157, plot.Axes.Right.Range.Max, 6);

        AsseCaricoTotale.Applica(plot, double.NaN, 1);
        Assert.Empty(plot.Axes.Rules.OfType<AsseCaricoTotale>());
    }
}
