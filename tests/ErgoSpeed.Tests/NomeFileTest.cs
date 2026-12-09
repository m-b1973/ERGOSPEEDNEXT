using ErgoSpeed.Data;
using ErgoSpeed.Reports;

namespace ErgoSpeed.Tests;

public class NomeFileTest
{
    private static readonly RiepilogoSessione Sessione = new(1, 2, "Mario Rossi/Bianchi", new DateTime(2026, 12, 9, 18, 5, 0),
        80, TipoSessione.Allenamento, null, 2, "Squat", false);

    [Theory]
    [InlineData("Rossi/Bianchi: prova?", "Rossi-Bianchi- prova-")]
    [InlineData("  Mario Rossi  ", "Mario Rossi")]
    [InlineData("...", "ErgoSpeed")]
    [InlineData("", "ErgoSpeed")]
    public void Pulito_SostituisceICaratteriNonValidi(string testo, string atteso) =>
        Assert.Equal(atteso, NomeFile.Pulito(testo));

    [Fact]
    public void Sessione_AtletaDataEOra()
    {
        Assert.Equal("Mario Rossi-Bianchi 2026-12-09 18.05.pdf", NomeFile.Sessione(Sessione, ".pdf"));
        Assert.Equal("Mario Rossi-Bianchi 2026-12-09 18.05 serie 2 campioni.csv",
            NomeFile.Sessione(Sessione, " serie 2 campioni.csv"));
    }

    [Fact]
    public void Atleta_NomeEGiorno() =>
        Assert.Equal("Mario Rossi profili 2026-12-09.pdf",
            NomeFile.Atleta(new Atleta(1, "Mario", "Rossi", null, null, null), new DateTime(2026, 12, 9), ".pdf"));

    [Fact]
    public void Periodo_ConESenzaFiltri()
    {
        Assert.Equal("sessioni tutti gli atleti.xlsx", NomeFile.Periodo(null, null, null, ".xlsx"));
        Assert.Equal("sessioni Mario Rossi dal 2026-11-01 al 2026-11-30.xlsx",
            NomeFile.Periodo("Mario Rossi", new DateTime(2026, 11, 1), new DateTime(2026, 11, 30), ".xlsx"));
    }

    [Fact]
    public void Profilo_NomeEsercizioEData() =>
        Assert.Equal("Mario Rossi profilo Squat 2026-12-01.pdf",
            NomeFile.Profilo(new Atleta(1, "Mario", "Rossi", null, null, null), "Squat", new DateTime(2026, 12, 1, 18, 30, 0), ".pdf"));
}
