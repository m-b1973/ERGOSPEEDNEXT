using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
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

    [Fact]
    public void ProfiloConFiltro_ProfonditaPerCaricoNelReport()
    {
        long atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        var squat = _db.Esercizio("Squat");
        long sessione = _db.Archivio.CreaSessione(atleta, new DateTime(2026, 12, 20, 18, 0, 0), 80, TipoSessione.Profilo);
        RipetizioneArchiviata Rip(double mpv, double mm) => new(new Ripetizione(1,
            new MisureFase(VersoFase.Concentrica, 0, 500, 0.5, mpv, mpv * 1.8, 0.2, 300),
            new MisurePropulsive(0.4, 0.8, mpv, 2000 - 1000 * mpv, 1000, 2000), null) { EccentricoDaInizialeMm = mm }, false, 0);
        foreach (var (carico, mm) in new[] { (60.0, 380.0), (100.0, 305.0), (140.0, 300.0) })
            _db.Archivio.SalvaSerie(new SerieDaSalvare(sessione, squat.Id, carico, StatoSerie.Completa, "serie", 0.1,
                MetricaPrincipale.Mpv, [], [Rip(1.3 - 0.005 * carico, mm)]));
        long id = new CreazioneProfilo(_db.Archivio).Crea(sessione, squat, MetricaPrincipale.Mpv).Profilo.Id;

        var dati = LetturaReport.Profilo(_db.Archivio, id, DateTime.Now);

        Assert.Equal([380.0, 305.0, 300.0], dati.Profilo.Profondita!.Select(p => p.MediaMm));
        Assert.Equal(25, dati.Profilo.TolleranzaProfonditaMm);
        byte[] pdf = PdfProfilo.Crea(dati, 0.9);
        AssertPdf(pdf);
        if (Environment.GetEnvironmentVariable("ERGOSPEED_PDF_PROVA") is { Length: > 0 } file) File.WriteAllBytes(file, pdf);
    }
}
