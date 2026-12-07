using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public class VelocitaDalVivoTest
{
    [Fact]
    public void VelocitaCostante_StessoValoreOvunque()
    {
        // 1 mm ogni 2 ms = 0,5 m/s
        var campioni = Enumerable.Range(0, 200).Select(i => new Campione(i * 0.002, 100 + i)).ToList();

        var traccia = VelocitaDalVivo.Calcola(campioni);

        Assert.Equal(200, traccia.Count);
        Assert.All(traccia, p => Assert.InRange(p.VelocitaMs, 0.4999, 0.5001));
        Assert.Equal(campioni.Select(c => c.PosizioneMm), traccia.Select(p => p.PosizioneMm));
    }

    [Fact]
    public void Fermo_VelocitaZero()
    {
        var traccia = VelocitaDalVivo.Calcola(new Traiettoria(400).Fermo(2).Campioni());

        Assert.All(traccia, p => Assert.Equal(0, p.VelocitaMs));
    }

    [Fact]
    public void Sinusoide_PiccoEntroIlTrePercento()
    {
        // ampiezza 300 mm, periodo 2 s: picco teorico 0,3 · 2π / 2 = 0,9425 m/s
        var campioni = SegnaliSintetici.DaFunzione(t => 400 + 300 * Math.Sin(Math.PI * t), 4);

        // ai bordi la sinusoide parte e finisce alla velocità massima: la differenza centrata diventa unilaterale
        double picco = VelocitaDalVivo.Calcola(campioni).Where(p => p.TempoS is > 0.1 and < 3.9).Max(p => Math.Abs(p.VelocitaMs));

        Assert.InRange(picco, 0.9425 * 0.97, 0.9425 * 1.03);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void PochiCampioni_NessunaEccezione(int quanti)
    {
        var campioni = Enumerable.Range(0, quanti).Select(i => new Campione(i * 0.01, 100)).ToList();

        var traccia = VelocitaDalVivo.Calcola(campioni);

        Assert.Equal(quanti, traccia.Count);
        Assert.All(traccia, p => Assert.Equal(0, p.VelocitaMs));
    }
}
