using ErgoSpeed.Analysis;
using ErgoSpeed.Device;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public class SensoreSimulatoTest
{
    private static readonly string File = Percorsi.Dati("registrazione_2024-11-02.csv");

    [Fact]
    public async Task Accelerato_InviaTuttiICampioniInOrdineConTempiRelativi()
    {
        await using var sensore = SensoreSimulato.DaFile(File, fattoreVelocita: 1000);
        var ricevuti = new List<Campione>();
        var stati = new List<StatoSensore>();
        sensore.CampioniRicevuti += (_, lotto) => { lock (ricevuti) ricevuti.AddRange(lotto); };
        sensore.StatoCambiato += (_, s) => { lock (stati) stati.Add(s); };

        await sensore.AvviaAsync();
        await sensore.Completato.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(7526, ricevuti.Count);
        Assert.Equal(0, ricevuti[0].TempoS, 9);
        Assert.Equal(699, ricevuti[0].PosizioneMm);
        Assert.True(ricevuti.Zip(ricevuti.Skip(1)).All(c => c.Second.TempoS > c.First.TempoS));
        Assert.Equal(new[] { StatoSensore.Acquisizione, StatoSensore.Collegato }, stati);
        Assert.Equal(StatoSensore.Collegato, sensore.Stato);
    }

    [Fact]
    public async Task Ferma_InterrompeLaRiproduzione()
    {
        await using var sensore = SensoreSimulato.DaFile(File, fattoreVelocita: 1);
        int quanti = 0;
        sensore.CampioniRicevuti += (_, lotto) => Interlocked.Add(ref quanti, lotto.Count);

        await sensore.AvviaAsync();
        // aspetta i primi campioni invece di un tempo fisso: con la suite in parallelo 200 ms a volte non bastavano
        var limite = DateTime.UtcNow.AddSeconds(5);
        while (Volatile.Read(ref quanti) == 0 && DateTime.UtcNow < limite) await Task.Delay(20);
        await sensore.FermaAsync();
        int dopoFerma = quanti;
        await Task.Delay(100);

        Assert.InRange(dopoFerma, 1, 7525);
        Assert.Equal(dopoFerma, quanti);
        Assert.Equal(StatoSensore.Collegato, sensore.Stato);
    }

    [Fact]
    public void FattoreVelocitaNonPositivo_Errore()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SensoreSimulato([new Campione(0, 1)], 0));
    }
}
