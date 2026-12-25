using ErgoSpeed.Reports;

namespace ErgoSpeed.Tests;

public sealed class PdfAnalisiTest
{
    private static readonly double[] X = Enumerable.Range(0, 2001).Select(i => i / 1000.0 - 0.5).ToArray();

    private static CurvaAnalisi Curva(bool seconda, double scala) =>
        new(seconda ? "rip. 5" : "rip. 2", seconda ? "#C2337A" : "#2D7DD2", X, X.Select(x => scala * Math.Sin(3 * x)).ToArray(), 2, seconda);

    private static DatiAnalisi Dati(bool confronto, double da = -0.2, double a = 1.2) => new("Mario Rossi · Squat, 25 kg", "Ripetizione 2 di 5",
        confronto ? [Curva(false, 1), Curva(true, 1.1)] : [Curva(false, 1)],
        confronto ? [Curva(false, 500), Curva(true, 480)] : [Curva(false, 500)],
        da, a, 100, [new PuntoAnalisi(1, 0, 0, 0, confronto ? (0.02, 5, 0.1) : null), new PuntoAnalisi(5, 0.5, 498, 0.99, null)],
        new TabellaAnalisi(["N°", "Punto", "s", "mm", "m/s"], [["1", "Inizio discesa", "0,000", "0", "0,00"]]),
        new TabellaAnalisi(["Misura", "10 Hz"], [["MPV (m/s)", "0,89"]]), "Nota.");

    private static void AssertPdf(byte[] pdf) => Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Crea_ConESenzaConfronto(bool confronto) => AssertPdf(PdfAnalisi.Crea(Dati(confronto)));

    [Fact]
    public void Crea_InquadraturaSenzaDatiEFiltriSpenti_NonFallisce() =>
        AssertPdf(PdfAnalisi.Crea(Dati(false, 10, 11) with { Velocita = [], Punti = [], TabellaPunti = new([], []), TabellaMisure = new([], []) }));

    [Fact]
    public void Inquadrata_TieneUnValoreOltreIBordi()
    {
        var c = new CurvaAnalisi("", "#000000", [0, 1, 2, 3, 4, 5], [0, 10, 20, 30, 40, 50], 1, false);
        Assert.Equal([1.0, 2, 3, 4], PdfAnalisi.Inquadrata(c, 1.5, 3.5).X);
        Assert.Equal([10.0, 20, 30, 40], PdfAnalisi.Inquadrata(c, 1.5, 3.5).Y);
        Assert.Equal(6, PdfAnalisi.Inquadrata(c, -1, 9).X.Length);
        Assert.Empty(PdfAnalisi.Inquadrata(c, 6, 9).X);
    }
}
