using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Reports;

namespace ErgoSpeed.Tests;

public sealed class ColonneAllenamentoTest
{
    [Fact]
    public void Predefinite_DieciFondamentali_PrimeNellaScelta()
    {
        Assert.Equal(10, ColonneAllenamento.Predefinite.Count);
        Assert.Contains("v_media", ColonneAllenamento.Predefinite);
        Assert.Contains("ampiezza_ecc", ColonneAllenamento.Predefinite);
        Assert.Contains("da_iniziale_ecc", ColonneAllenamento.Predefinite);
        Assert.True(ColonneAllenamento.Scelte.Take(10).All(m => ColonneAllenamento.Predefinite.Contains(m.Id)));
        Assert.Equal(CatalogoMetriche.DiRipetizione.Count, ColonneAllenamento.Scelte.Count);
    }

    [Fact]
    public void Leggi_VuotoOIllegibile_Predefinite()
    {
        Assert.Equal(ColonneAllenamento.Predefinite, ColonneAllenamento.Leggi(null));
        Assert.Equal(ColonneAllenamento.Predefinite, ColonneAllenamento.Leggi("niente;di;buono"));
    }

    [Fact]
    public void ScriviELeggi_AndataERitorno_AncheNessuna()
    {
        Assert.True(ColonneAllenamento.Leggi(ColonneAllenamento.Scrivi(["acc_media", "durata"])).SetEquals(["acc_media", "durata"]));
        Assert.Empty(ColonneAllenamento.Leggi(ColonneAllenamento.Scrivi([])));
    }

    [Fact]
    public void Leggi_ScelteSalvateConMetricheTolte_RestanoLeAltre()
    {
        Assert.True(ColonneAllenamento.Leggi("rfd;durata;tempo_forza_max;forza_max").SetEquals(["durata"]));
        Assert.Equal(ColonneAllenamento.Predefinite, ColonneAllenamento.Leggi("rfd;rfd_ecc;potenza_max_kg"));
    }

    [Fact]
    public void VMedia_ColonnaASe()
    {
        var vMedia = CatalogoMetriche.DiRipetizione.Single(m => m.Id == "v_media");

        Assert.True(ColonneAllenamento.Visibile(vMedia, new HashSet<string> { "v_media" }));
        Assert.False(ColonneAllenamento.Visibile(vMedia, new HashSet<string> { "mpv" }));
        // scelte salvate dalla 1.0.18: togliere la V media e tenere l'MPV resta così
        Assert.True(ColonneAllenamento.Leggi(ColonneAllenamento.Scrivi(["mpv", "durata"])).SetEquals(["mpv", "durata"]));
    }

    [Fact]
    public void SceltePrimaDella1018_ConMpv_RitrovanoLaVMedia()
    {
        // prima "mpv" voleva dire "la velocità principale della serie, MPV o V media"
        Assert.True(ColonneAllenamento.Leggi("mpv;durata").SetEquals(["mpv", "v_media", "durata"]));
        Assert.True(ColonneAllenamento.Leggi("durata").SetEquals(["durata"]));
    }
}
