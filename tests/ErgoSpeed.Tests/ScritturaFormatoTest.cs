using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Formati;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public class ScritturaFormatoTest
{
    private static IReadOnlyList<Campione> AndataERitorno(IReadOnlyList<Campione> campioni)
    {
        var scrittore = new StringWriter();
        FormatoErgoSpeed.ScriviGrezzo(scrittore, campioni);
        return FormatoErgoSpeed.LeggiGrezzo(new StringReader(scrittore.ToString()));
    }

    [Fact]
    public void ScritturaELettura_StessiCampioni()
    {
        Campione[] campioni = [new(0.0015108, 325), new(0.003, 324), new(0.0045, 325), new(0.2284, 325)];

        var riletti = AndataERitorno(campioni);

        Assert.Equal(campioni.Length, riletti.Count);
        for (int i = 0; i < campioni.Length; i++)
        {
            Assert.Equal(campioni[i].PosizioneMm, riletti[i].PosizioneMm);
            Assert.Equal(campioni[i].TempoS, riletti[i].TempoS, 6);
        }
    }

    [Fact]
    public void Intestazione_ESegnoDelDtSecondoIlVerso()
    {
        var scrittore = new StringWriter();

        FormatoErgoSpeed.ScriviGrezzo(scrittore, [new(0.001, 325), new(0.002, 324), new(0.003, 325)]);

        var righe = scrittore.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.StartsWith("Ergo01;", righe[0]);
        Assert.StartsWith("-", righe[3].Split(';')[3].Trim());   // 325 → 324: scende
        Assert.DoesNotContain("-", righe[4].Split(';')[3]);      // 324 → 325: sale
    }

    [Fact]
    public void RegistrazioneReale_SopravviveAScritturaELettura()
    {
        var originali = FormatoErgoSpeed.LeggiFileGrezzo(Percorsi.Dati("registrazione_2024-11-02.csv"));

        var riletti = AndataERitorno(originali);

        Assert.Equal(originali.Count, riletti.Count);
        Assert.Equal(originali.Select(c => c.PosizioneMm), riletti.Select(c => c.PosizioneMm));
    }

    [Fact]
    public void ScriviFileGrezzo_CreaUnFileLeggibile()
    {
        string percorso = Path.Combine(Path.GetTempPath(), $"ergospeed-test-{Guid.NewGuid():N}.csv");
        try
        {
            FormatoErgoSpeed.ScriviFileGrezzo(percorso, [new(0.01, 100), new(0.02, 101)]);

            Assert.Equal(2, FormatoErgoSpeed.LeggiFileGrezzo(percorso).Count);
        }
        finally
        {
            File.Delete(percorso);
        }
    }
}
