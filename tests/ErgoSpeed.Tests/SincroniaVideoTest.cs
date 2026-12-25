using ErgoSpeed.Analysis.Video;

namespace ErgoSpeed.Tests;

public sealed class SincroniaVideoTest
{
    [Fact]
    public void UnPunto_StessaVelocita()
    {
        var s = new SincroniaVideo(new PuntoSincronia(VideoS: 7.5, SerieS: 5.0));
        Assert.Equal(1, s.Rapporto);
        Assert.Equal(6.0, s.SerieS(8.5), 9);
        Assert.Equal(2.5, s.VideoS(0), 9);
    }

    [Fact]
    public void DuePunti_VideoAlRallentatore()
    {
        // 240 fotogrammi al secondo salvati a 30: 8 secondi di video per ogni secondo vero
        var s = new SincroniaVideo(new PuntoSincronia(10, 5), new PuntoSincronia(90, 15));
        Assert.Equal(8, s.Rapporto, 9);
        Assert.Equal(10, s.SerieS(50), 9);
        Assert.Equal(50, s.VideoS(10), 9);
        Assert.Equal(15, s.SerieS(90), 9);
    }

    [Fact]
    public void Sposta_MuoveTuttoSenzaCambiareIlRapporto()
    {
        var s = new SincroniaVideo(new PuntoSincronia(10, 5), new PuntoSincronia(90, 15)).Sposta(0.5);
        Assert.Equal(8, s.Rapporto, 9);
        Assert.Equal(10.5, s.VideoS(5), 9);
    }

    [Theory]
    [InlineData(12, 5.5, false)] // troppo vicini: l'errore di un fotogramma falserebbe il rapporto
    [InlineData(8, 15, false)]   // il video andrebbe all'indietro
    [InlineData(10, 15, false)]
    [InlineData(20, 15, true)]
    [InlineData(2, 1, true)]     // il secondo punto può venire prima
    public void SecondoPunto_Controllato(double video, double serie, bool valido)
    {
        string? problema = SincroniaVideo.Problema(new PuntoSincronia(10, 5), new PuntoSincronia(video, serie));
        Assert.Equal(valido, problema is null);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(29.97)]
    [InlineData(120)]
    [InlineData(239.76)]
    public void Fotogrammi_AvantiEIndietroSenzaSaltarne(double alSecondo)
    {
        var f = new Fotogrammi(alSecondo);
        for (int i = 0; i < 2000; i++)
        {
            Assert.Equal(i, f.Indice(f.Inizio(i)));
            Assert.Equal(i, f.Indice(f.Centro(i)));
        }
        Assert.Equal(0, f.Indice(-1));
    }
}
