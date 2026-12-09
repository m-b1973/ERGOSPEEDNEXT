using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace ErgoSpeed.Tests;

public class LibrerieReportTest
{
    [Fact]
    public void PdfConGraficoScottPlotEFoglioExcel_SiGeneranoNelloStessoProgramma()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var grafico = new ScottPlot.Plot();
        grafico.Add.Scatter(new double[] { 0, 1, 2 }, new double[] { 1, 0.8, 0.6 });
        byte[] png = grafico.GetImageBytes(400, 300, ScottPlot.ImageFormat.Png);

        byte[] pdf = Document.Create(d => d.Page(p => p.Content().Column(c =>
        {
            c.Item().Text("Velocità media 0,82 m/s – R² 0,99 · perdita 10%");
            c.Item().Image(png);
        }))).GeneratePdf();

        using var cartella = new XLWorkbook();
        cartella.Worksheets.Add("Prova").Cell(1, 1).Value = 1.5;
        using var flusso = new MemoryStream();
        cartella.SaveAs(flusso);

        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png[..4]);
        Assert.True(flusso.Length > 0);
    }
}
