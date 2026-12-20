using ErgoSpeed.Reports;

namespace ErgoSpeed.Tests;

public sealed class FormatoReportTest
{
    [Theory]
    [InlineData(-0.3, "0", "0")]
    [InlineData(-0.004, "0.00", "0,00")]
    [InlineData(-100.4, "0", "-100")]
    [InlineData(250.2, "0", "250")]
    [InlineData(double.NaN, "0", "–")]
    public void Num_MaiMenoZero(double valore, string formato, string atteso) =>
        Assert.Equal(atteso, FormatoReport.Num(valore, formato));
}
