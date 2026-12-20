using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Reports;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class MisureAllenamentoTest
{
    private static readonly Ripetizione Squat =
        AnalisiSerie.Analizza(Traiettoria.Squat(1).Campioni(), new ParametriRilevamento(), 100).Single();

    [Fact]
    public void Display_VelocitaMaxTempoSpazioEProfonditaDallaPosizioneIniziale()
    {
        var display = MisureAllenamento.Display(iniziaConEccentrica: true);
        Assert.Equal(["v_picco", "tempo_picco_v", "spazio_picco_v", "da_iniziale_ecc"], display.Select(m => m.Id));
        Assert.Equal(
            [Squat.Concentrica.VelocitaPiccoMs, Squat.Concentrica.TempoAlPiccoS, Squat.Concentrica.PosizionePiccoMm, Squat.EccentricoDaInizialeMm],
            display.Select(m => m.Valore(Squat)));
    }

    [Fact]
    public void Display_EserciziCheInizianoInSalita_SpostamentoEccentricoTotale()
    {
        var ultima = MisureAllenamento.Display(iniziaConEccentrica: false)[^1];

        Assert.Equal("ampiezza_ecc", ultima.Id);
        Assert.Equal(Squat.Eccentrica!.AmpiezzaMm, ultima.Valore(Squat));
    }

    [Fact]
    public void Grafico_LeNuoveMisureOltreAQuelleDiPrima()
    {
        Assert.Equal(["v_picco", "tempo_picco_v", "spazio_picco_v", "ampiezza", "oltre_iniziale", "da_iniziale_ecc", "ampiezza_ecc",
                "parziale_ecc", "durata", "durata_ecc"],
            MisureAllenamento.DelGrafico(MetricaPrincipale.Mpv).Select(m => m.Id));
    }

    [Fact]
    public void Grafico_ConVelocitaMediaPrincipale_SiPuoScegliereAncheMpv()
    {
        // con la MPV come metrica principale c'è già: è la prima voce del grafico
        var mpv = MisureAllenamento.DelGrafico(MetricaPrincipale.VelocitaMedia)[0];

        Assert.Equal("mpv", mpv.Id);
        Assert.Equal(Squat.Propulsiva.MpvMs, mpv.Valore(Squat));
    }

    [Fact]
    public void SenzaDiscesa_MisureEccentricheAssenti()
    {
        var soloSalita = new Ripetizione(1, Squat.Concentrica, Squat.Propulsiva, null);

        Assert.All(MisureAllenamento.DelGrafico(MetricaPrincipale.Mpv),
            m => Assert.Equal(m.Eccentrica || m.Id == "oltre_iniziale", double.IsNaN(m.Valore(soloSalita))));
    }
}
