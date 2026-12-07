using ErgoSpeed.Device.Protocollo;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public class DecodificatoreReportTest
{
    [Fact]
    public void ReportDiDati_OttoCampioniConPosizioniETempiCumulativi()
    {
        var campioni = new DecodificatoreReport().Decodifica(ReportReali.Dati1);

        Assert.NotNull(campioni);
        Assert.Equal(new double[] { 325, 324, 323, 322, 321, 320, 319, 318 }, campioni.Select(c => c.PosizioneMm));
        Assert.Equal(18130 / 12e6, campioni[0].TempoS, 12);
        Assert.Equal(144538 / 12e6, campioni[^1].TempoS, 12);
        Assert.True(campioni.Zip(campioni.Skip(1)).All(c => c.Second.TempoS > c.First.TempoS));
    }

    [Fact]
    public void ReportConsecutivi_IlTempoProsegue()
    {
        var decodificatore = new DecodificatoreReport();
        decodificatore.Decodifica(ReportReali.Dati1);

        var secondo = decodificatore.Decodifica(ReportReali.Dati2)!;

        Assert.Equal(317, secondo[0].PosizioneMm);
        Assert.Equal(290496 / 12e6, secondo[^1].TempoS, 12);
    }

    [Fact]
    public void ReportDaFermo_PosizioneCostanteETempoCheAvanza()
    {
        var campioni = new DecodificatoreReport().Decodifica(ReportReali.Riposo)!;

        Assert.All(campioni, c => Assert.Equal(8, c.PosizioneMm));
        Assert.Equal(21496762 / 12e6, campioni[^1].TempoS, 9);
    }

    [Fact]
    public void RispostaIdentificazione_ScartataSenzaFarAvanzareIlTempo()
    {
        var decodificatore = new DecodificatoreReport();

        Assert.Null(decodificatore.Decodifica(ReportReali.RispostaIdentificazione));
        Assert.Equal(1, decodificatore.ReportScartati);
        Assert.Equal(18130 / 12e6, decodificatore.Decodifica(ReportReali.Dati1)![0].TempoS, 12);
    }

    [Fact]
    public void ReportDa64ByteSenzaId_Accettato()
    {
        var campioni = new DecodificatoreReport().Decodifica(ReportReali.Dati1.AsSpan(1));

        Assert.NotNull(campioni);
        Assert.Equal(325, campioni[0].PosizioneMm);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(63)]
    [InlineData(66)]
    public void LunghezzaInattesa_Scartato(int lunghezza)
    {
        var decodificatore = new DecodificatoreReport();

        Assert.Null(decodificatore.Decodifica(new byte[lunghezza]));
        Assert.Equal(1, decodificatore.ReportScartati);
    }

    [Fact]
    public void IntervalloZero_ReportScartato()
    {
        var report = ReportReali.Dati1;
        // quarto record (byte 25-32 del report): intervallo a zero
        report[28] = 0; report[29] = 0; report[30] = 0; report[31] = 0;

        Assert.Null(new DecodificatoreReport().Decodifica(report));
    }

    [Fact]
    public void Azzera_IlTempoRiparteDaZero()
    {
        var decodificatore = new DecodificatoreReport();
        decodificatore.Decodifica(ReportReali.Dati1);
        decodificatore.Decodifica(ReportReali.RispostaIdentificazione);

        decodificatore.Azzera();

        Assert.Equal(0, decodificatore.ReportScartati);
        Assert.Equal(18120 / 12e6, decodificatore.Decodifica(ReportReali.Dati2)![0].TempoS, 12);
    }

    [Fact]
    public void TipoScheda_SecondoByteDelPrimoRecord()
    {
        Assert.Equal(3, ProtocolloErgoSpeed.TipoScheda(ReportReali.RispostaIdentificazione));
        Assert.Equal(3, ProtocolloErgoSpeed.TipoScheda(ReportReali.RispostaIdentificazioneConResidui));
        Assert.Null(ProtocolloErgoSpeed.TipoScheda(new byte[5]));
        Assert.Null(ProtocolloErgoSpeed.TipoScheda(new byte[65]));
    }

    [Fact]
    public void Comandi_NoveByteConIdDollaroELettera()
    {
        Assert.Equal(new byte[] { 0x00, 0x24, 0x46, 0, 0, 0, 0, 0, 0 }, ProtocolloErgoSpeed.Avvio);
        Assert.Equal(new byte[] { 0x00, 0x24, 0x54, 0, 0, 0, 0, 0, 0 }, ProtocolloErgoSpeed.Stop);
        Assert.Equal(new byte[] { 0x00, 0x24, 0x44, 0, 0, 0, 0, 0, 0 }, ProtocolloErgoSpeed.Identificazione);
    }

    [Fact]
    public void PosizioneSottoZero_NumeroConSegno()
    {
        var campioni = new DecodificatoreReport().Decodifica(ReportReali.SottoZero)!;

        Assert.Equal(new double[] { 2, 1, 1, 0, -1, -1, -1, 0 }, campioni.Select(c => c.PosizioneMm));
    }
}
