using System.Text;
using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Reports;

namespace ErgoSpeed.Tests;

public sealed class FigureGuidaTest
{
    /// <summary>Stime che dipendono da un profilo: gli esempi sono di una serie senza carichi diversi.</summary>
    private static readonly string[] SenzaEsempio = ["percentuale_1rm", "ripetizioni_rimaste"];

    [Fact]
    public void OgniMetricaDiRipetizione_HaEsempioEGrafico() =>
        Assert.All(CatalogoMetriche.DiRipetizione.Where(m => !SenzaEsempio.Contains(m.Id)), m =>
        {
            Assert.False(string.IsNullOrWhiteSpace(m.Esempio), m.Id);
            var figura = Assert.Single(FigureGuida.Tutte, f => f.Ids.Contains(m.Id));
            Assert.Contains(figura.Titolo, m.Esempio);
        });

    [Fact]
    public void OgniFigura_EUnPngERiguardaMetricheEsistenti() =>
        Assert.All(FigureGuida.Tutte, f =>
        {
            Assert.Equal("PNG", Encoding.ASCII.GetString(f.Png, 1, 3));
            Assert.All(f.Ids, id => Assert.Contains(CatalogoMetriche.Tutte, m => m.Id == id));
        });

    [Fact]
    public void GuidaIntera_OgniFiguraUnaVoltaSolaNelGruppoDellaPrimaMetrica()
    {
        var perGruppo = FigureGuida.PerGruppo(CatalogoMetriche.Tutte);

        Assert.Equal(FigureGuida.Tutte.Select(f => f.Nome).Order(), perGruppo.SelectMany(g => g).Select(f => f.Nome).Order());
        Assert.Contains(perGruppo[GruppoMetrica.Spinta], f => f.Nome == "mpv");
        Assert.Equal(["segnale", "ripetizione_squat", "ripetizione_salto", "salita_lenta"],
            perGruppo[GruppoMetrica.Basi].Select(f => f.Nome));
    }

    [Fact]
    public void Ricerca_LaFiguraCompareNelGruppoDellaMetricaTrovata()
    {
        // il grafico della potenza è nel gruppo Spinta; cercando la massa del sistema compare tra le basi
        var perGruppo = FigureGuida.PerGruppo(CatalogoMetriche.Tutte.Where(m => m.Id == "potenza_media_spinta"));

        Assert.Equal("potenza", Assert.Single(perGruppo[GruppoMetrica.Spinta]).Nome);
        Assert.Equal("potenza", Assert.Single(FigureGuida.PerGruppo(CatalogoMetriche.Tutte.Where(m => m.Id == "base_massa"))[GruppoMetrica.Basi]).Nome);
        Assert.Empty(FigureGuida.PerGruppo(CatalogoMetriche.Tutte.Where(m => m.Id == "uno_rm")));
    }

    [Fact]
    public void Pdf_ContieneIGrafici()
    {
        var mpv = CatalogoMetriche.Tutte.Where(m => m.Id == "mpv").ToList();
        var immagine = FigureGuida.PerGruppo(mpv).SelectMany(g => g).Single().Png;

        Assert.True(PdfGuida.Crea(mpv).Length > immagine.Length / 3);
        Assert.Contains("/Subtype /Image", Encoding.Latin1.GetString(PdfGuida.Crea(mpv)));
    }
}
