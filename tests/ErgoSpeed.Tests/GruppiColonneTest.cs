using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Reports;

namespace ErgoSpeed.Tests;

public sealed class GruppiColonneTest
{
    [Fact]
    public void Leggi_VuotoOIllegibile_Predefiniti()
    {
        Assert.Equal(GruppiColonne.Predefiniti, GruppiColonne.Leggi(null));
        Assert.Equal(GruppiColonne.Predefiniti, GruppiColonne.Leggi("niente;di;buono"));
    }

    [Fact]
    public void ScriviELeggi_AndataERitorno_ProfiliMaiTraIGruppi()
    {
        var scelti = new[] { GruppoMetrica.Forza, GruppoMetrica.Velocita };

        var letti = GruppiColonne.Leggi(GruppiColonne.Scrivi(scelti));

        Assert.True(letti.SetEquals(scelti));
        Assert.DoesNotContain(GruppoMetrica.Profili, GruppiColonne.Tutti);
        Assert.DoesNotContain(GruppoMetrica.Basi, GruppiColonne.Tutti);
    }

    [Fact]
    public void Leggi_NessunGruppo_RestaNessuno() =>
        Assert.Empty(GruppiColonne.Leggi(GruppiColonne.Scrivi([])));
}
