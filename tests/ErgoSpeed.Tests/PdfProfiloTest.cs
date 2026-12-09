using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Reports;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class PdfProfiloTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();

    public void Dispose() => _db.Dispose();

    private static void AssertPdf(byte[] pdf) => Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));

    [Fact]
    public void ProfiloDallArchivio_SalvaScriveIlFile()
    {
        long atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        long id = DatiReportProva.Profilo(_db.Archivio, atleta, _db.Esercizio("Squat").Id, new DateTime(2026, 12, 1));
        string percorso = Path.Combine(_db.Cartella, "profilo.pdf");

        PdfProfilo.Salva(LetturaReport.Profilo(_db.Archivio, id, DateTime.Now), 0.9, percorso);

        AssertPdf(File.ReadAllBytes(percorso));
    }

    [Fact]
    public void ProfiloSenzaForzaVelocita_Pdf()
    {
        long atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        var cv = CalcoloProfili.CaricoVelocita(
            new[] { 60.0, 100, 140 }.Select(c => new PuntoCaricoVelocita(c, 1.3 - 0.005 * c)), 0.3, MetricaPrincipale.Mpv);
        long id = _db.Archivio.SalvaProfilo(atleta, _db.Esercizio("Panca piana").Id, new DateTime(2026, 12, 1), null, cv, null);

        AssertPdf(PdfProfilo.Crea(LetturaReport.Profilo(_db.Archivio, id, DateTime.Now), 0.9));
    }
}
