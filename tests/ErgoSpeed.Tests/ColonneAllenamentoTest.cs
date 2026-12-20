using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Reports;

namespace ErgoSpeed.Tests;

public sealed class ColonneAllenamentoTest
{
    [Fact]
    public void Predefinite_NoveFondamentali_PrimeNellaScelta()
    {
        Assert.Equal(9, ColonneAllenamento.Predefinite.Count);
        Assert.Contains("ampiezza_ecc", ColonneAllenamento.Predefinite);
        Assert.Contains("da_iniziale_ecc", ColonneAllenamento.Predefinite);
        Assert.True(ColonneAllenamento.Scelte.Take(9).All(m => ColonneAllenamento.Predefinite.Contains(m.Id)));
        Assert.Equal(CatalogoMetriche.DiRipetizione.Count - 1, ColonneAllenamento.Scelte.Count);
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
        Assert.True(ColonneAllenamento.Leggi(ColonneAllenamento.Scrivi(["rfd", "durata"])).SetEquals(["rfd", "durata"]));
        Assert.Empty(ColonneAllenamento.Leggi(ColonneAllenamento.Scrivi([])));
    }

    [Fact]
    public void VelocitaPrincipale_ValeAnchePerVMedia()
    {
        var vMedia = CatalogoMetriche.DiRipetizione.Single(m => m.Id == "v_media");

        Assert.True(ColonneAllenamento.Visibile(vMedia, new HashSet<string> { "mpv" }));
        Assert.False(ColonneAllenamento.Visibile(vMedia, new HashSet<string> { "rfd" }));
    }
}
