using ErgoSpeed.Analysis.Metriche;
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

        AssertPdf(PdfSessione.Crea(LetturaReport.Sessione(_db.Archivio, _sessione), 0.9));
    }

    [Fact]
    public void SessioneImportataDaRiepilogo_SenzaMpvNeDiscesa_Pdf()
    {
        _db.Archivio.SalvaSerie(new SerieDaSalvare(_sessione, _db.Esercizio("Squat").Id, 60, StatoSerie.Completa, "importato",
            0.1, MetricaPrincipale.VelocitaMedia, [],
            [new RipetizioneArchiviata(RipDaRiepilogo(1, 0.8), false, null), new RipetizioneArchiviata(RipDaRiepilogo(2, 0.75), false, null)],
            OrigineSerie.ImportataRiepilogo));

        AssertPdf(PdfSessione.Crea(LetturaReport.Sessione(_db.Archivio, _sessione), 0.9));
    }

    [Fact]
    public void SessioneSenzaSerie_Pdf() => AssertPdf(PdfSessione.Crea(LetturaReport.Sessione(_db.Archivio, _sessione), 0.9));

    [Fact]
    public void MolteSerie_PiuPagine_Pdf()
    {
        for (int i = 0; i < 12; i++)
            Serie(_db.Archivio, _sessione, _db.Esercizio("Squat").Id, 40 + 5 * i,
                Enumerable.Range(1, 8).Select(n => (Rip(n, 1.0 - 0.02 * n, 0.9), false, (double?)(0.02 * n))).ToArray());

        AssertPdf(PdfSessione.Crea(LetturaReport.Sessione(_db.Archivio, _sessione), 0.9));
    }

    [Fact]
    public void Salva_ScriveIlFile()
    {
        string percorso = Path.Combine(_db.Cartella, "sessione.pdf");

        PdfSessione.Salva(LetturaReport.Sessione(_db.Archivio, _sessione), 0.9, percorso);

        AssertPdf(File.ReadAllBytes(percorso));
    }

    [Fact]
    public void SessioneDiProfilo_ConDueProfili_PiuPagineDiQuellaSenza()
    {
        long atleta = _db.Archivio.Sessioni(new FiltroSessioni()).Single(s => s.Id == _sessione).AtletaId;
        Serie(_db.Archivio, _sessione, _db.Esercizio("Squat").Id, 60, (Rip(1, 1.0, 0.9), false, 0.0));
        byte[] senza = PdfSessione.Crea(LetturaReport.Sessione(_db.Archivio, _sessione), 0.9);
        Profilo(_db.Archivio, atleta, _db.Esercizio("Squat").Id, new DateTime(2026, 12, 1), sessione: _sessione);
        Profilo(_db.Archivio, atleta, _db.Esercizio("Panca piana").Id, new DateTime(2026, 12, 1), sessione: _sessione);

        byte[] con = PdfSessione.Crea(LetturaReport.Sessione(_db.Archivio, _sessione), 0.9);

        AssertPdf(con);
        Assert.True(Pagine(con) >= Pagine(senza) + 2, $"pagine con profili {Pagine(con)}, senza {Pagine(senza)}");
    }

    /// <summary>Conta gli oggetti pagina del PDF ("/Type /Page" non seguito da "s").</summary>
    private static int Pagine(byte[] pdf) =>
        System.Text.RegularExpressions.Regex.Matches(System.Text.Encoding.Latin1.GetString(pdf), @"/Type\s*/Page(?!s)").Count;

    [Fact]
    public void Colonne_NumeroPoiPrincipaliDiSalitaPoiDiDiscesa()
    {
        var discesa = CatalogoMetriche.Principali.Where(m => m.Id.EndsWith("_ecc", StringComparison.Ordinal) || m.Id == "rapporto_ecc_conc");
        var salita = CatalogoMetriche.Principali.Except(discesa);

        Assert.Equal(["N°", .. salita.Select(m => m.Intestazione), .. discesa.Select(m => m.Intestazione)],
            PdfSessione.Colonne(MetricaPrincipale.Mpv));
        Assert.Contains("V media concentrica (m/s)", PdfSessione.Colonne(MetricaPrincipale.VelocitaMedia));
        Assert.Contains("Accelerazione media concentrica (m/s²)", PdfSessione.Colonne(MetricaPrincipale.Mpv));
        Assert.DoesNotContain(PdfSessione.Colonne(MetricaPrincipale.Mpv), c => c.StartsWith("Forza", StringComparison.Ordinal));
        Assert.DoesNotContain("MPV (m/s)", PdfSessione.Colonne(MetricaPrincipale.VelocitaMedia));
    }
}
