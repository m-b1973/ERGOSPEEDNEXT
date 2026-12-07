using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public class ElaborazioneSegnaleTest
{
    [Fact]
    public void Ricampiona_InterpolaLinearmenteEConverteInMetri()
    {
        var y = ElaborazioneSegnale.Ricampiona([new Campione(0, 0), new Campione(0.01, 10)], 1000);

        Assert.Equal(11, y.Length);
        Assert.InRange(y[5], 0.00499, 0.00501);
        Assert.InRange(y[10], 0.00999, 0.01001);
    }

    [Fact]
    public void Filtro_LasciaInvariatoUnSegnaleCostante()
    {
        var costante = Enumerable.Repeat(0.5, 2000).ToArray();

        var filtrato = FiltroButterworth.FiltraFaseZero(costante, 1000, 10);

        Assert.All(filtrato, v => Assert.InRange(v, 0.4999, 0.5001));
    }

    [Fact]
    public void Sinusoide_VelocitaDiPiccoEntroIlDuePerCento()
    {
        // 400 - 300 cos(2π·0,5·t) mm: velocità di picco teorica 2π·0,5·0,3 = 0,9425 m/s
        var campioni = SegnaliSintetici.DaFunzione(t => 400 - 300 * Math.Cos(2 * Math.PI * 0.5 * t), 4.0);

        var segnale = ElaborazioneSegnale.Elabora(campioni);

        double teorica = 2 * Math.PI * 0.5 * 0.3;
        Assert.InRange(segnale.VelocitaMs.Max(), teorica * 0.98, teorica * 1.02);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void PochiCampioni_SegnaleVuotoSenzaEccezioni(int quanti)
    {
        var campioni = Enumerable.Range(0, quanti).Select(i => new Campione(i * 0.01, 100)).ToList();

        var segnale = ElaborazioneSegnale.Elabora(campioni);

        Assert.Equal(0, segnale.Lunghezza);
    }

    [Fact]
    public void DueCampioniVicini_NessunaEccezione()
    {
        var segnale = ElaborazioneSegnale.Elabora([new Campione(0, 100), new Campione(0.001, 101)]);

        Assert.True(segnale.Lunghezza <= 2);
    }

    [Fact]
    public void Derivata_ComeDifferenzeCentrali()
    {
        var d = ElaborazioneSegnale.Derivata([0, 1, 4, 9], 1);

        Assert.Equal(new double[] { 1, 2, 4, 5 }, d);
    }
}
