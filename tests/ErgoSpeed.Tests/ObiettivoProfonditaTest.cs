using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class ObiettivoProfonditaTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();

    public void Dispose() => _db.Dispose();

    [Fact]
    public void PerAtletaEdEsercizio_SiCambiaESiToglie()
    {
        long a = _db.Archivio.CreaAtleta("Mario", "Rossi"), b = _db.Archivio.CreaAtleta("Anna", "Bianchi");
        long squat = _db.Esercizio("Squat").Id, stacco = _db.Esercizio("Stacco da terra").Id;
        Assert.Null(_db.Archivio.ObiettivoProfondita(a, squat));

        _db.Archivio.ImpostaObiettivoProfondita(a, squat, 550);
        _db.Archivio.ImpostaObiettivoProfondita(a, squat, 600);
        Assert.Equal(600, _db.Archivio.ObiettivoProfondita(a, squat));
        Assert.Null(_db.Archivio.ObiettivoProfondita(b, squat));
        Assert.Null(_db.Archivio.ObiettivoProfondita(a, stacco));

        _db.Archivio.ImpostaObiettivoProfondita(a, squat, null);
        Assert.Null(_db.Archivio.ObiettivoProfondita(a, squat));
    }

    [Fact]
    public void ValoriAssurdi_Rifiutati()
    {
        long a = _db.Archivio.CreaAtleta("Mario", "Rossi"), squat = _db.Esercizio("Squat").Id;

        Assert.Throws<ArgumentException>(() => _db.Archivio.ImpostaObiettivoProfondita(a, squat, 5));
        Assert.Throws<ArgumentException>(() => _db.Archivio.ImpostaObiettivoProfondita(a, squat, double.NaN));
    }
}
