using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Formati;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public class FormatoErgoSpeedTest
{
    [Fact]
    public void LeggeLaRegistrazioneDelVecchioProgramma()
    {
        var campioni = FormatoErgoSpeed.LeggiFileGrezzo(Percorsi.Dati("registrazione_2024-11-02.csv"));

        Assert.Equal(7526, campioni.Count);
        Assert.Equal(new Campione(0.0141, 699), campioni[0]);
        Assert.Equal(new Campione(13.2258, 40), campioni[^1]);
    }

    [Fact]
    public void FileDiAltroTipo_DaErroreChiaro()
    {
        var testo = "Nome;Esercizio;Carico\nmatteo;squat;10\n";

        var errore = Assert.Throws<FormatException>(() => FormatoErgoSpeed.LeggiGrezzo(new StringReader(testo)));
        Assert.Contains("File non compatibile", errore.Message);
    }

    [Fact]
    public void RigheIncompleteNonNumericheETempiNonCrescenti_VengonoScartati()
    {
        var testo = "Ergo01;\nTempo;Posizione;Velocita;dt\n"
                  + "0.1 ; 10 ; 0 ; 0\n"
                  + "0.05 ; 11 ; 0 ; 0\n"  // tempo che torna indietro: scartata
                  + "0.2 ; 12\n"           // solo due colonne: riga troncata, scartata
                  + "0.25 ; NaN ; 0 ; 0\n" // valore non finito: scartata
                  + "0.3 ; 13 ; 0 ; 0\n"
                  + "13.2258 ; 4";          // ultima riga tagliata a meta (era 40): scartata

        var campioni = FormatoErgoSpeed.LeggiGrezzo(new StringReader(testo));

        Assert.Equal(new[] { new Campione(0.1, 10), new Campione(0.3, 13) }, campioni);
    }

    [Fact]
    public void FileSenzaCampioni_DaErroreChiaro()
    {
        var testo = "Ergo01;\nTempo;Posizione;Velocita;dt\n";

        Assert.Throws<FormatException>(() => FormatoErgoSpeed.LeggiGrezzo(new StringReader(testo)));
    }
}
