using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public class CalcoloMisureTest
{
    private static readonly ParametriRilevamento Predefiniti = new();

    // 0,5 s fermo, salita 100 → 700 mm in 0,5 s, 0,5 s fermo
    private static (SegnaleFiltrato Segnale, Fase Salita) Salita()
    {
        var segnale = ElaborazioneSegnale.Elabora(new Traiettoria(100).Fermo(0.5).VaiA(700, 0.5).Fermo(0.5).Campioni());
        var fase = Assert.Single(RilevatoreFasi.Trova(segnale, Predefiniti));
        return (segnale, fase);
    }

    [Fact]
    public void MisuraFase_SalitaAMezzoCoseno()
    {
        var (segnale, fase) = Salita();

        var m = CalcoloMisure.MisuraFase(segnale, fase, Predefiniti);

        Assert.Equal(VersoFase.Concentrica, m.Verso);
        Assert.InRange(m.AmpiezzaMm, 595, 605);
        Assert.InRange(m.DurataS, 0.48, 0.52);
        Assert.InRange(m.VelocitaMediaMs, 1.16, 1.22);
        Assert.Equal(m.AmpiezzaMm / 1000 / m.DurataS, m.VelocitaMediaMs, 12);
        Assert.InRange(m.VelocitaPiccoMs, 1.885 * 0.98, 1.885 * 1.02);
        Assert.InRange(m.TempoAlPiccoS, 0.22, 0.27);
        Assert.InRange(m.PosizionePiccoMm, 280, 320);
        Assert.InRange(m.InizioS, 0.48, 0.52);
    }

    [Fact]
    public void FasePropulsiva_DurataEntroQuindiciMillisecondi()
    {
        var (segnale, fase) = Salita();

        var p = CalcoloMisure.MisuraPropulsiva(segnale, fase, Predefiniti, massaSistemaKg: 50);

        Assert.InRange(p.DurataPropulsivaS, 0.401 - 0.015, 0.401 + 0.015);
        Assert.InRange(p.PercentualePropulsiva, 0.75, 0.88);
        Assert.True(p.MpvMs > CalcoloMisure.MisuraFase(segnale, fase, Predefiniti).VelocitaMediaMs);
    }

    [Fact]
    public void FasePropulsiva_ForzaEPotenza()
    {
        var (segnale, fase) = Salita();

        var p = CalcoloMisure.MisuraPropulsiva(segnale, fase, Predefiniti, massaSistemaKg: 50);

        Assert.InRange(p.ForzaMediaN, 616 * 0.95, 616 * 1.05);
        Assert.True(p.PotenzaMediaW > 0);
        Assert.True(p.PotenzaPiccoW >= p.PotenzaMediaW);
    }

    [Fact]
    public void FaseEccentrica_VelocitaInValorePositivo()
    {
        var segnale = ElaborazioneSegnale.Elabora(new Traiettoria(700).Fermo(0.5).VaiA(100, 0.8).Fermo(0.5).Campioni());
        var fase = Assert.Single(RilevatoreFasi.Trova(segnale, Predefiniti));

        var m = CalcoloMisure.MisuraFase(segnale, fase, Predefiniti);

        Assert.Equal(VersoFase.Eccentrica, m.Verso);
        Assert.InRange(m.VelocitaMediaMs, 0.70, 0.78);
        Assert.Equal(m.AmpiezzaMm / 1000 / m.DurataS, m.VelocitaMediaMs, 12);
        Assert.InRange(m.VelocitaPiccoMs, 1.178 * 0.98, 1.178 * 1.02);
    }
}
