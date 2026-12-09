using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class IconaTest
{
    private static readonly string Percorso =
        Path.Combine(Percorsi.Radice, "src", "ErgoSpeed.App", "Risorse", "ErgoSpeedNext.ico");

    /// <summary>Lati delle immagini nel file .ico (0 nell'intestazione vuol dire 256).</summary>
    private static List<int> Lati()
    {
        using var r = new BinaryReader(File.OpenRead(Percorso));
        Assert.Equal(0, r.ReadUInt16()); // riservato
        Assert.Equal(1, r.ReadUInt16()); // 1 = icona
        int quante = r.ReadUInt16();
        var lati = new List<int>();
        for (int i = 0; i < quante; i++)
        {
            int larghezza = r.ReadByte(), altezza = r.ReadByte();
            Assert.Equal(larghezza, altezza);
            lati.Add(larghezza == 0 ? 256 : larghezza);
            r.ReadBytes(14); // resto della voce
        }
        return lati;
    }

    [Fact]
    public void Icona_HaTutteLeDimensioniDiWindows() =>
        Assert.Equal([16, 24, 32, 48, 64, 128, 256], Lati().Order());
}
