using ClosedXML.Excel;
using ErgoSpeed.Data;
using ErgoSpeed.Reports;
using ErgoSpeed.Tests.Supporto;
using static ErgoSpeed.Tests.Supporto.DatiReportProva;

namespace ErgoSpeed.Tests;

public sealed class EsportazioneExcelTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();
    private readonly long _atleta;
    private readonly long _sessione;

    public EsportazioneExcelTest()
    {
        _atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        _sessione = _db.Archivio.CreaSessione(_atleta, new DateTime(2026, 12, 1, 18, 0, 0), 80, TipoSessione.Allenamento);
    }

    public void Dispose() => _db.Dispose();

    private long Squat => _db.Esercizio("Squat").Id;

    private static int Indice<T>(IReadOnlyList<Colonna<T>> colonne, string intestazione) =>
        colonne.Select((c, i) => (c, i)).Single(x => x.c.Intestazione == intestazione).i + 1;

    private string Esporta()
    {
        string percorso = Path.Combine(_db.Cartella, "prova.xlsx");
        var sessioni = LetturaReport.Sessioni(_db.Archivio, new FiltroSessioni(AtletaId: _atleta));
        EsportazioneExcel.Salva(sessioni, LetturaReport.Profili(_db.Archivio, sessioni), percorso);
        return percorso;
    }

    [Fact]
    public void FoglioRipetizioni_NumeriComeNumeriEMancantiVuoti()
    {
        Serie(_db.Archivio, _sessione, Squat, 60, (Rip(1, 0.95, 0.85), false, 0.1), (Rip(2, 0.9, 0.8, discesaMs: null), false, 0.15));

        using var cartella = new XLWorkbook(Esporta());

        var foglio = cartella.Worksheet("Ripetizioni");
        var colonne = ColonneReport.Ripetizioni;
        Assert.Equal("MPV (m/s)", foglio.Cell(1, Indice(colonne, "MPV (m/s)")).GetString());
        Assert.True(foglio.Cell(1, 1).Style.Font.Bold);
        var mpv = foglio.Cell(2, Indice(colonne, "MPV (m/s)"));
        Assert.Equal(XLDataType.Number, mpv.DataType);
        Assert.Equal(0.95, mpv.GetDouble(), 9);
        Assert.Equal(XLDataType.DateTime, foglio.Cell(2, 1).DataType);
        Assert.Equal(new DateTime(2026, 12, 1, 18, 0, 0), foglio.Cell(2, 1).GetDateTime());
        Assert.Equal(1.6, foglio.Cell(2, Indice(colonne, "Ecc./Conc.")).GetDouble(), 9);
        Assert.True(foglio.Cell(3, Indice(colonne, "Durata eccentrica (s)")).IsEmpty());
        Assert.Equal(15, foglio.Cell(3, Indice(colonne, "Perdita (%)")).GetDouble(), 9);
        Assert.True(foglio.Cell(4, 1).IsEmpty());
    }

    [Fact]
    public void FoglioProfili_UnaRigaPerProfilo()
    {
        Serie(_db.Archivio, _sessione, Squat, 60, (Rip(1, 0.95, 0.85), false, 0.0));
        Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 11, 1));

        using var cartella = new XLWorkbook(Esporta());

        var foglio = cartella.Worksheet("Profili");
        var colonne = ColonneReport.Profili;
        Assert.Equal("Mario Rossi", foglio.Cell(2, Indice(colonne, "Atleta")).GetString());
        Assert.Equal("Squat", foglio.Cell(2, Indice(colonne, "Esercizio")).GetString());
        Assert.Equal(200, foglio.Cell(2, Indice(colonne, "1RM (kg)")).GetDouble(), 6);
        Assert.Equal(1000, foglio.Cell(2, Indice(colonne, "Pmax (W)")).GetDouble(), 6);
        Assert.Equal(60, foglio.Cell(2, Indice(colonne, "Carico ottimale (kg)")).GetDouble(), 6);
        Assert.True(foglio.Cell(3, 1).IsEmpty());
    }

    [Fact]
    public void FileApertoDaUnAltroProgramma_IOException()
    {
        string percorso = Esporta();
        using var bloccato = new FileStream(percorso, FileMode.Open, FileAccess.Read, FileShare.None);

        var sessioni = LetturaReport.Sessioni(_db.Archivio, new FiltroSessioni(AtletaId: _atleta));
        Assert.ThrowsAny<IOException>(() => EsportazioneExcel.Salva(sessioni, [], percorso));
    }

    // EsportazioneExcelTest
    [Fact]
    public void Ripetizioni_TutteLeMetricheDellElenco()
    {
        var intestazioni = ColonneReport.Ripetizioni.Select(c => c.Intestazione).ToList();
        Assert.All(ErgoSpeed.Analysis.Metriche.CatalogoMetriche.DiRipetizione, m => Assert.Contains(m.Intestazione, intestazioni));
        Assert.Contains("Potenza media di spinta (W)", intestazioni);
        Assert.Equal(intestazioni.Count, intestazioni.Distinct().Count());
    }

    [Fact]
    public void Ripetizioni_PrimaLeConcentricheePoiLeEccentriche()
    {
        var blocchi = ErgoSpeed.Analysis.Metriche.CatalogoMetriche.DiRipetizione
            .ToDictionary(m => m.Intestazione, ColonneReport.Blocco);
        var ordine = ColonneReport.Ripetizioni.Select(c => c.Intestazione).Where(blocchi.ContainsKey)
            .Select(i => blocchi[i]).ToList();
        Assert.Equal(ordine.OrderBy(b => (int)b), ordine);
        Assert.Contains(ColonneReport.BloccoEsportazione.Concentrica, ordine);
        Assert.Contains(ColonneReport.BloccoEsportazione.Eccentrica, ordine);

        var intestazioni = ColonneReport.Ripetizioni.Select(c => c.Intestazione).ToList();
        Assert.True(intestazioni.IndexOf("Durata concentrica (s)") < intestazioni.IndexOf("V media eccentrica (m/s)"));
        Assert.True(intestazioni.IndexOf("Spostamento eccentrico totale (mm)") < intestazioni.IndexOf("Fase isometrica (s)"));
    }
}
