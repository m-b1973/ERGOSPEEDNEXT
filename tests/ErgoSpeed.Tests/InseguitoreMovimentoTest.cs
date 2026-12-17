using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Formati;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class InseguitoreMovimentoTest
{
    private static List<double> Profondita(IReadOnlyList<Campione> campioni, ParametriRilevamento p)
    {
        var inseguitore = new InseguitoreMovimento(p);
        var finite = new List<double>();
        bool prima = false;
        foreach (var c in campioni)
        {
            inseguitore.Aggiungi(c);
            if (prima && !inseguitore.InDiscesa) finite.Add(inseguitore.DiscesaMm!.Value);
            prima = inseguitore.InDiscesa;
        }
        return finite;
    }

    [Fact]
    public void RegistrazioneVera_UgualeAlloSpostamentoEccentricoSalvato()
    {
        var campioni = FormatoErgoSpeed.LeggiFileGrezzo(Directory.GetFiles(AppContext.BaseDirectory, "registrazione_2024-11-02.csv",
            SearchOption.AllDirectories)[0]);
        var p = new ParametriRilevamento();

        var dalVivo = Profondita(campioni, p);
        var salvate = AnalisiSerie.Analizza(campioni, p, 100).Select(r => r.Eccentrica!.AmpiezzaMm).ToList();

        Assert.Equal(salvate.Count, dalVivo.Count);
        Assert.All(salvate.Zip(dalVivo), x => Assert.InRange(x.Second - x.First, -2, 2));
    }

    [Fact]
    public void DuranteLaDiscesa_IlValoreCresce_EPoiRestaFermo()
    {
        var inseguitore = new InseguitoreMovimento(new ParametriRilevamento());
        foreach (var c in new Traiettoria(700).Fermo(0.5).VaiA(300, 0.6).Campioni()) inseguitore.Aggiungi(c);
        Assert.True(inseguitore.InDiscesa);
        Assert.InRange(inseguitore.DiscesaMm!.Value, 390, 402);

        inseguitore = new InseguitoreMovimento(new ParametriRilevamento());
        foreach (var c in new Traiettoria(700).Fermo(0.5).VaiA(100, 0.8).Fermo(0.3).VaiA(700, 0.6).Fermo(3).Campioni())
            inseguitore.Aggiungi(c);
        Assert.False(inseguitore.InDiscesa);
        Assert.InRange(inseguitore.DiscesaMm!.Value, 595, 602);
    }

    [Fact]
    public void OscillazioniPiccole_NonContano()
    {
        var inseguitore = new InseguitoreMovimento(new ParametriRilevamento());
        foreach (var c in new Traiettoria(700).Fermo(0.5).VaiA(640, 0.3).Fermo(0.3).VaiA(700, 0.3).Fermo(0.5).Campioni())
            inseguitore.Aggiungi(c);

        Assert.Null(inseguitore.DiscesaMm);
    }

    [Fact]
    public void ConcentricaConFiloCheRientra_DiscesaNellAltroVerso()
    {
        var p = new ParametriRilevamento { ConcentricaVersoAlto = false };
        var finite = Profondita(new Traiettoria(100).Fermo(0.5).VaiA(700, 0.8).Fermo(0.3).VaiA(100, 0.6).Fermo(0.5).Campioni(), p);

        Assert.InRange(Assert.Single(finite), 595, 602);
    }
}
