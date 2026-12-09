using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Reports;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class PdfAtletaTest : IDisposable
{
    private static readonly Atleta Mario = new(1, "Mario", "Rossi", "Juniores", null, null);
    private static readonly Esercizio Squat = new(1, "Squat", true, true, 1.0, 0.30, 100, null);
    private static readonly Esercizio Panca = new(2, "Panca piana", true, true, 0.0, 0.17, 100, null);

    private readonly DatabaseTemporaneo _db = new();

    public void Dispose() => _db.Dispose();

    private static void AssertPdf(byte[] pdf) => Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));

    private static ProfiloSalvato Profilo(long id, DateTime data, double spostamento = 0, double caricoOttimale = 60,
        bool conForzaVelocita = true)
    {
        var cv = CalcoloProfili.CaricoVelocita(
            new[] { 60.0, 100, 140 }.Select(c => new PuntoCaricoVelocita(c, 1.3 + spostamento - 0.005 * c)), 0.3,
            MetricaPrincipale.Mpv);
        var fv = new ProfiloForzaVelocita(2000, 2, 1000, -1000, 0.85, 80, caricoOttimale,
            [new PuntoForzaVelocita(60, 1000, 1), new PuntoForzaVelocita(100, 1200, 0.8), new PuntoForzaVelocita(140, 1400, 0.6)]);
        return new ProfiloSalvato(id, 1, 1, data, null, cv, conForzaVelocita ? fv : null);
    }

    [Fact]
    public void DueEserciziConStoria_Pdf()
    {
        var dati = new DatiAtleta(Mario, 81.5,
        [
            new ProfiliEsercizio(Panca, [Profilo(3, new DateTime(2026, 12, 3))]),
            new ProfiliEsercizio(Squat, [Profilo(1, new DateTime(2026, 11, 1)), Profilo(2, new DateTime(2026, 12, 5), 0.1)]),
        ], new DateTime(2026, 12, 9));

        AssertPdf(PdfAtleta.Crea(dati, r2Minimo: 0.9));
    }

    [Fact]
    public void ProfiloSenzaForzaVelocitaECaricoOttimaleNegativo_Pdf()
    {
        var dati = new DatiAtleta(Mario, null,
        [
            new ProfiliEsercizio(Panca, [Profilo(3, new DateTime(2026, 12, 3), conForzaVelocita: false)]),
            new ProfiliEsercizio(Squat, [Profilo(1, new DateTime(2026, 12, 1), caricoOttimale: -18.3)]),
        ], new DateTime(2026, 12, 9));

        AssertPdf(PdfAtleta.Crea(dati, r2Minimo: 0.9));
    }

    [Fact]
    public void AtletaSenzaProfili_Pdf() =>
        AssertPdf(PdfAtleta.Crea(new DatiAtleta(Mario, 80, [], new DateTime(2026, 12, 9)), r2Minimo: 0.9));

    [Fact]
    public void DallArchivio_SalvaScriveIlFile()
    {
        long atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        DatiReportProva.Profilo(_db.Archivio, atleta, _db.Esercizio("Squat").Id, new DateTime(2026, 12, 1));
        string percorso = Path.Combine(_db.Cartella, "atleta.pdf");

        PdfAtleta.Salva(LetturaReport.Atleta(_db.Archivio, atleta, DateTime.Now), 0.9, percorso);

        AssertPdf(File.ReadAllBytes(percorso));
    }
}
