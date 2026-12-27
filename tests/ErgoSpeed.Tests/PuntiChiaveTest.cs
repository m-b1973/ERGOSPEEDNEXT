using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class PuntiChiaveTest
{
    private static (SegnaleFiltrato S, IReadOnlyList<Ripetizione> R) Analizza(List<Campione> c, ParametriRilevamento? p = null) =>
        (ElaborazioneSegnale.Elabora(c), AnalisiSerie.Analizza(c, p ?? new ParametriRilevamento(), 100));

    [Fact]
    public void Squat_TuttiIPuntiInOrdine_DAccordoConLeMisure()
    {
        var (s, ripetizioni) = Analizza(Traiettoria.Squat(3).Campioni());
        Assert.Equal(3, ripetizioni.Count);
        foreach (var r in ripetizioni)
        {
            var punti = PuntiChiave.Di(s, r, true);
            Assert.Equal(Enum.GetValues<TipoPunto>().Order(), punti.Select(p => p.Tipo).Order());
            Assert.Equal(punti.Select(p => p.TempoS).Order(), punti.Select(p => p.TempoS));
            PuntoChiave P(TipoPunto t) => punti.Single(p => p.Tipo == t);
            Assert.Equal(r.Concentrica.VelocitaPiccoMs, P(TipoPunto.Picco).VelocitaMs, 6);
            Assert.Equal(r.TempoAlPiccoS, P(TipoPunto.Picco).TempoS - P(TipoPunto.Inversione).TempoS, 6);
            Assert.Equal(r.Concentrica.AmpiezzaMm, P(TipoPunto.FineSalita).PosizioneMm - P(TipoPunto.InizioSalita).PosizioneMm, 6);
            double iniziale = PuntiChiave.PosizioneInizialeMm(s, r, true);
            Assert.Equal(700, iniziale, 8.0);
            Assert.Equal(r.EccentricoDaInizialeMm, iniziale - P(TipoPunto.PuntoBasso).PosizioneMm, 6);
            Assert.Equal(r.ConcentricoOltreInizialeMm, P(TipoPunto.PuntoAlto).PosizioneMm - iniziale, 6);
            Assert.Equal("Fine salita", P(TipoPunto.FineSalita).Nome);
        }
    }

    [Fact]
    public void Zero_PosizioneInizialeAncheSenzaDiscesa_AltrimentiInizioSalita()
    {
        var (s, r) = Analizza(Traiettoria.Squat(3).Campioni());
        var (mm, iniziale) = PuntiChiave.Zero(s, r, 1, true);
        Assert.True(iniziale);
        Assert.Equal(PuntiChiave.PosizioneInizialeMm(s, r[1], true), mm, 6);

        // la seconda senza discesa: vale la posizione iniziale delle altre
        var senza = r.Select(x => x with { Eccentrica = null, EccentricoDaInizialeMm = double.NaN }).ToList();
        (mm, iniziale) = PuntiChiave.Zero(s, [r[0], senza[1], r[2]], 1, true);
        Assert.True(iniziale);
        Assert.Equal(700, mm, 8.0);

        (mm, iniziale) = PuntiChiave.Zero(s, senza, 1, true);
        Assert.False(iniziale);
        Assert.Equal(PuntiChiave.Di(s, senza[1], true).Single(p => p.Tipo == TipoPunto.InizioSalita).PosizioneMm, mm, 6);
    }

    [Fact]
    public void SensoreInAlto_PuntoBassoDoveIlFiloEPiuLungo()
    {
        var campioni = Traiettoria.Squat(2).Campioni().Select(c => new Campione(c.TempoS, 1000 - c.PosizioneMm)).ToList();
        var (s, ripetizioni) = Analizza(campioni, new ParametriRilevamento { ConcentricaVersoAlto = false });
        Assert.Equal(2, ripetizioni.Count);
        foreach (var r in ripetizioni)
        {
            var punti = PuntiChiave.Di(s, r, false);
            Assert.Equal(900, punti.Single(p => p.Tipo == TipoPunto.PuntoBasso).PosizioneMm, 8.0);
            Assert.Equal(300, punti.Single(p => p.Tipo == TipoPunto.PuntoAlto).PosizioneMm, 8.0);
            Assert.Equal(300, PuntiChiave.PosizioneInizialeMm(s, r, false), 8.0);
        }
    }

    [Fact]
    public void Salto_PuntoAltoDopoLaFineDellaSalita()
    {
        var (s, ripetizioni) = Analizza(DallaPosizioneInizialeTest.Salti());
        foreach (var r in ripetizioni)
        {
            var punti = PuntiChiave.Di(s, r, true);
            Assert.Equal(950, punti.Single(p => p.Tipo == TipoPunto.PuntoAlto).PosizioneMm, 8.0);
            Assert.Equal(700, PuntiChiave.PosizioneInizialeMm(s, r, true), 8.0);
        }
    }

    [Fact]
    public void IniziaInSalita_NienteInversioneNePosizioneIniziale()
    {
        var c = new Traiettoria(100).Fermo(0.5).VaiA(700, 0.7).Fermo(0.4).VaiA(100, 0.9).Fermo(0.5).Campioni();
        var (s, ripetizioni) = Analizza(c, new ParametriRilevamento { IniziaConEccentrica = false });
        var punti = PuntiChiave.Di(s, Assert.Single(ripetizioni), true);
        Assert.DoesNotContain(punti, p => p.Tipo is TipoPunto.Inversione or TipoPunto.PuntoBasso);
        Assert.Equal(TipoPunto.InizioSalita, punti[0].Tipo);
        Assert.True(double.IsNaN(PuntiChiave.PosizioneInizialeMm(s, ripetizioni[0], true)));
    }

    [Theory]
    [InlineData(TipoPunto.InizioSalita)]
    [InlineData(TipoPunto.InizioDiscesa)]
    [InlineData(TipoPunto.Picco)]
    public void Scarto_PortaIlPuntoSceltoNelloStessoIstante(TipoPunto tipo)
    {
        var (s, r) = Analizza(Traiettoria.Squat(3).Campioni());
        var a = PuntiChiave.Di(s, r[0], true);
        var b = PuntiChiave.Di(s, r[2], true);
        double scarto = PuntiChiave.Scarto(a, b, tipo);
        Assert.True(scarto > 1);
        Assert.Equal(a.Single(p => p.Tipo == tipo).TempoS, b.Single(p => p.Tipo == tipo).TempoS - scarto, 9);
        Assert.Equal(-scarto, PuntiChiave.Scarto(b, a, tipo), 9);
    }

    [Fact]
    public void Scarto_SenzaDiscesaInUna_AllineaLInizioDellaSalita()
    {
        var (s, r) = Analizza(Traiettoria.Squat(2).Campioni());
        var a = PuntiChiave.Di(s, r[0] with { Eccentrica = null }, true);
        var b = PuntiChiave.Di(s, r[1], true);
        Assert.Equal(PuntiChiave.Scarto(a, b, TipoPunto.InizioSalita), PuntiChiave.Scarto(a, b, TipoPunto.InizioDiscesa));
        Assert.Equal(0, PuntiChiave.Scarto([], b, TipoPunto.Picco));
    }

    [Fact]
    public void SenzaSegnale_Vuoto()
    {
        var (_, ripetizioni) = Analizza(Traiettoria.Squat(1).Campioni());
        Assert.Empty(PuntiChiave.Di(SegnaleFiltrato.Vuoto, ripetizioni[0], true));
    }
}
