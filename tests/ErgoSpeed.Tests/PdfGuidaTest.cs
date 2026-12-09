using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Reports;

namespace ErgoSpeed.Tests;

public sealed class PdfGuidaTest
{
    private static void AssertPdf(byte[] pdf) => Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));

    [Fact]
    public void TutteLeMetriche_Pdf() => AssertPdf(PdfGuida.Crea(CatalogoMetriche.Tutte));

    [Fact]
    public void RicercaSenzaRisultati_PdfConAvviso() => AssertPdf(PdfGuida.Crea([]));
}
