using ErgoSpeed.Analysis.Video;

namespace ErgoSpeed.Tests;

public class OrologioVideoTest
{
    [Theory]
    [InlineData(1.0)]
    [InlineData(0.25)]
    public void Segue_il_tempo_dello_schermo_alla_velocita_scelta(double velocita)
    {
        var o = new OrologioVideo { Velocita = velocita };
        o.Parti(3);
        Assert.Equal(3, o.Avanza(100), 9);
        for (int i = 1; i <= 60; i++) o.Avanza(100 + i / 60.0);
        Assert.Equal(3 + velocita, o.Avanza(101), 9);
    }

    [Fact]
    public void Se_manca_il_fotogramma_aspetta_invece_di_staccarsi()
    {
        var o = new OrologioVideo();
        o.Parti(3);
        o.Avanza(100);
        for (int i = 1; i <= 20; i++)
        {
            Assert.True(o.Avanza(100 + i * 0.016) <= 3 + 0.016 + 1e-9);
            o.Aspetta(3);
        }
        Assert.Equal(3.016, o.Avanza(100.336), 9);
    }

    [Fact]
    public void Aspetta_non_porta_mai_avanti()
    {
        var o = new OrologioVideo();
        o.Parti(3);
        o.Aspetta(5);
        Assert.Equal(3, o.Avanza(100), 9);
    }

    [Fact]
    public void Dopo_un_blocco_dello_schermo_riprende_da_dov_era()
    {
        var o = new OrologioVideo();
        o.Parti(3);
        o.Avanza(100);
        Assert.Equal(3, o.Avanza(102), 9);
        Assert.Equal(3.02, o.Avanza(102.02), 9);
    }

    [Theory]
    [InlineData(240, 1.0, 60)]
    [InlineData(240, 0.5, 120)]
    [InlineData(240, 0.25, 240)]
    [InlineData(30, 1.0, 30)]
    public void Prepara_solo_i_fotogrammi_che_lo_schermo_mostra(int alSecondo, double velocita, int attesi)
    {
        var s = new SceltaFotogrammi(velocita);
        Assert.Equal(attesi, Enumerable.Range(0, alSecondo).Count(i => s.Serve(7 + i / (double)alSecondo)));
    }
}
