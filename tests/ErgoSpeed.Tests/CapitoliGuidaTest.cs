using System.Text;
using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Reports;

namespace ErgoSpeed.Tests;

public sealed class CapitoliGuidaTest
{
    [Fact]
    public void OgniCapitolo_HaProControESceltaEFigureEsistenti() =>
        Assert.All(CapitoliGuida.Tutti, c =>
        {
            Assert.NotEmpty(c.Pro);
            Assert.NotEmpty(c.Contro);
            Assert.NotEmpty(c.Scelta);
            Assert.All(c.Figure, f => Assert.Equal("PNG", Encoding.ASCII.GetString(f.Png, 1, 3)));
        });

    [Fact]
    public void OgniFonte_ECitataAlmenoUnaVolta() =>
        Assert.Equal(CapitoliGuida.Fonti, CapitoliGuida.FontiCitate(CapitoliGuida.Tutti));

    [Fact]
    public void Cerca_TrovaPerTestoOTitoloDellaParte()
    {
        Assert.Contains(CapitoliGuida.Cerca("butterworth"), c => c.Titolo == "Filtro a 10 Hz");
        Assert.Equal(CapitoliGuida.Tutti.Count, CapitoliGuida.Cerca("scelte di metodo").Count);
        Assert.Equal(CapitoliGuida.Tutti.Count, CapitoliGuida.Cerca("bibliografia").Count);
        Assert.Empty(CapitoliGuida.Cerca("zzz"));
    }

    [Fact]
    public void Pdf_ConICapitoli_PiuGrandeESenzaErrori()
    {
        byte[] senza = PdfGuida.Crea([]), con = PdfGuida.Crea([], CapitoliGuida.Tutti);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(con, 0, 4));
        Assert.True(con.Length > senza.Length + 100_000);
    }
}
