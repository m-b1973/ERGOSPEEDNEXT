using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class InseguitoreMovimentoTest
{
    private static InseguitoreMovimento Segui(Traiettoria t, ParametriRilevamento? p = null)
    {
        var inseguitore = new InseguitoreMovimento(p ?? new ParametriRilevamento());
        foreach (var c in t.Campioni()) inseguitore.Aggiungi(c);
        return inseguitore;
    }

    private static Traiettoria InPiedi() => new Traiettoria(700).Fermo(0.5);

    [Fact]
    public void Squat_ZeroInPiedi_NegativoSotto_ERestaIlPuntoPiuBasso()
    {
        var inFondo = Segui(InPiedi().VaiA(210, 0.8));
        Assert.InRange(inFondo.PosizioneMm!.Value, -491, -489);
        Assert.InRange(inFondo.EstremoMm!.Value, -491, -489);

        var risalito = Segui(InPiedi().VaiA(210, 0.8).Fermo(0.3).VaiA(700, 0.6).Fermo(3));
        Assert.InRange(risalito.PosizioneMm!.Value, -1, 1);
        Assert.InRange(risalito.EstremoMm!.Value, -491, -489);
    }

    [Fact]
    public void SostaInDiscesa_NonCambiaIlPuntoPiuBasso() =>
        Assert.InRange(Segui(InPiedi().VaiA(400, 0.5).Fermo(2).VaiA(210, 0.8).Fermo(1)).EstremoMm!.Value, -491, -489);

    [Fact]
    public void Salto_LAtterraggioNonCancellaIlPuntoPiuBasso()
    {
        var salto = Segui(InPiedi().VaiA(210, 0.8).VaiA(1150, 0.6).VaiA(700, 0.4).Fermo(1));

        Assert.InRange(salto.EstremoMm!.Value, -491, -489);
    }

    [Fact]
    public void RipetizioneSuccessiva_MenoProfonda_SostituisceLaPrecedente() =>
        Assert.InRange(Segui(InPiedi().VaiA(100, 0.8).VaiA(700, 0.6).VaiA(300, 0.8).VaiA(700, 0.6)).EstremoMm!.Value, -401, -399);

    [Fact]
    public void OscillazioniPiccole_NessunPuntoPiuBasso() =>
        Assert.Null(Segui(InPiedi().VaiA(640, 0.3).Fermo(0.3).VaiA(700, 0.3).Fermo(0.5)).EstremoMm);

    [Fact]
    public void SerieAvviataPrimaDiAlzarsi_LoZeroEInPiedi()
    {
        var seduto = new Traiettoria(0).Fermo(3).VaiA(540, 1);

        Assert.InRange(Segui(seduto.Fermo(2)).PosizioneMm!.Value, -1, 1);
        var squat = Segui(new Traiettoria(0).Fermo(3).VaiA(540, 1).Fermo(1).VaiA(30, 0.8).Fermo(2));
        Assert.InRange(squat.PosizioneMm!.Value, -511, -509);
        Assert.InRange(squat.EstremoMm!.Value, -511, -509);
        var senzaSosta = Segui(new Traiettoria(0).Fermo(3).VaiA(540, 1).VaiA(30, 0.8).Fermo(2));
        Assert.InRange(senzaSosta.EstremoMm!.Value, -511, -509);
    }

    [Fact]
    public void ZeroScelto_NonSiSpostaDaSolo()
    {
        var inseguitore = new InseguitoreMovimento(new ParametriRilevamento());
        int i = 0;
        foreach (var c in new Traiettoria(0).Fermo(1).VaiA(540, 1).Fermo(2).Campioni())
        {
            inseguitore.Aggiungi(c);
            if (i++ == 0) inseguitore.Azzera();
        }

        Assert.InRange(inseguitore.PosizioneMm!.Value, 539, 541);
    }

    [Fact]
    public void EsercizioCheParteDalBasso_PuntoPiuAltoPositivo()
    {
        var stacco = Segui(new Traiettoria(100).Fermo(0.5).VaiA(650, 0.8).Fermo(0.3).VaiA(100, 0.8).Fermo(0.5),
            new ParametriRilevamento { IniziaConEccentrica = false });

        Assert.InRange(stacco.EstremoMm!.Value, 549, 551);
        Assert.InRange(stacco.PosizioneMm!.Value, -1, 1);
    }

    [Fact]
    public void Azzera_LaPosizioneAttualeDiventaZero()
    {
        var inseguitore = Segui(InPiedi().VaiA(210, 0.8));
        inseguitore.Azzera();

        Assert.Equal(0, inseguitore.PosizioneMm);
        Assert.Null(inseguitore.EstremoMm);
        Assert.InRange(inseguitore.ZeroMm, 209, 211);
    }

    [Fact]
    public void EstremoInCorso_FinoAllaRisalita_ENonTornaConLAtterraggio()
    {
        Assert.True(Segui(InPiedi().VaiA(400, 0.8)).EstremoInCorso);
        Assert.False(Segui(InPiedi().VaiA(400, 0.8).VaiA(500, 0.3)).EstremoInCorso);
        // dopo il salto si torna giù fino in piedi: la profondità mostrata resta quella già conclusa
        Assert.False(Segui(InPiedi().VaiA(400, 0.8).VaiA(950, 0.5).VaiA(700, 0.3).Fermo(1)).EstremoInCorso);
        Assert.True(Segui(InPiedi().VaiA(400, 0.8).VaiA(700, 0.6).Fermo(1).VaiA(450, 0.6)).EstremoInCorso);
    }

    [Fact]
    public void DiscesaSottoIlMinimoDellEsercizio_LaProfonditaSiVede() =>
        Assert.InRange(Segui(InPiedi().VaiA(420, 0.8), new ParametriRilevamento { AmpiezzaMinimaMm = 300 }).EstremoMm!.Value, -281, -279);
}
