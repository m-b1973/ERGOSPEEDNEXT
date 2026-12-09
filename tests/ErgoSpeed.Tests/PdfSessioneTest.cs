using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Reports;
using ErgoSpeed.Tests.Supporto;
using static ErgoSpeed.Tests.Supporto.DatiReportProva;

namespace ErgoSpeed.Tests;

public sealed class PdfSessioneTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();
    private readonly long _sessione;

    public PdfSessioneTest()
    {
        long atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        _sessione = _db.Archivio.CreaSessione(atleta, new DateTime(2026, 12, 1, 18, 0, 0), 80, TipoSessione.Allenamento);
    }

    public void Dispose() => _db.Dispose();

    private static void AssertPdf(byte[] pdf) => Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));

    [Fact]
    public void SessioneConPiuSerieEscluseESenzaDiscesa_Pdf()
    {
        Serie(_db.Archivio, _sessione, _db.Esercizio("Squat").Id, 60, (Rip(1, 1.0, 0.9), false, 0.0),
            (Rip(2, 1.2, 1.0), true, null), (Rip(3, 0.85, 0.8), false, 0.15));
        Serie(_db.Archivio, _sessione, _db.Esercizio("Stacco da terra").Id, 100, (Rip(1, 0.7, 0.6, discesaMs: null), false, 0.0));
        _db.Archivio.AggiornaNoteSessione(_sessione, "Buona sessione; gambe stanche");

        AssertPdf(PdfSessione.Crea(LetturaReport.Sessione(_db.Archivio, _sessione)));
    }

    [Fact]
    public void SessioneImportataDaRiepilogo_SenzaMpvNeDiscesa_Pdf()
    {
        _db.Archivio.SalvaSerie(new SerieDaSalvare(_sessione, _db.Esercizio("Squat").Id, 60, StatoSerie.Completa, "importato",
            0.1, MetricaPrincipale.VelocitaMedia, [],
            [new RipetizioneArchiviata(RipDaRiepilogo(1, 0.8), false, null), new RipetizioneArchiviata(RipDaRiepilogo(2, 0.75), false, null)],
            OrigineSerie.ImportataRiepilogo));

        AssertPdf(PdfSessione.Crea(LetturaReport.Sessione(_db.Archivio, _sessione)));
    }

    [Fact]
    public void SessioneSenzaSerie_Pdf() => AssertPdf(PdfSessione.Crea(LetturaReport.Sessione(_db.Archivio, _sessione)));

    [Fact]
    public void MolteSerie_PiuPagine_Pdf()
    {
        for (int i = 0; i < 12; i++)
            Serie(_db.Archivio, _sessione, _db.Esercizio("Squat").Id, 40 + 5 * i,
                Enumerable.Range(1, 8).Select(n => (Rip(n, 1.0 - 0.02 * n, 0.9), false, (double?)(0.02 * n))).ToArray());

        AssertPdf(PdfSessione.Crea(LetturaReport.Sessione(_db.Archivio, _sessione)));
    }

    [Fact]
    public void Salva_ScriveIlFile()
    {
        string percorso = Path.Combine(_db.Cartella, "sessione.pdf");

        PdfSessione.Salva(LetturaReport.Sessione(_db.Archivio, _sessione), percorso);

        AssertPdf(File.ReadAllBytes(percorso));
    }
}
