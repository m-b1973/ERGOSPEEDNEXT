using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class ArchivioTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();

    private Archivio Archivio => _db.Archivio;

    public void Dispose() => _db.Dispose();

    [Fact]
    public void NuovoDatabase_EserciziPredefiniti()
    {
        var esercizi = Archivio.Esercizi();

        Assert.Equal(new[] { "Panca piana", "Salto (CMJ)", "Squat", "Stacco da terra", "Trazioni alla sbarra" },
            esercizi.Select(e => e.Nome));
        var squat = _db.Esercizio("Squat");
        Assert.Equal((0.30, 1.0, 100.0, true, true), (squat.MvtMs, squat.QuotaMassaCorporea, squat.AmpiezzaMinimaMm,
            squat.ConcentricaVersoAlto, squat.IniziaConEccentrica));
        Assert.Equal((0.17, 0.0), (_db.Esercizio("Panca piana").MvtMs, _db.Esercizio("Panca piana").QuotaMassaCorporea));
        Assert.False(_db.Esercizio("Stacco da terra").IniziaConEccentrica);
        Assert.Equal(0.15, _db.Esercizio("Stacco da terra").MvtMs);
    }

    [Fact]
    public void Esercizi_InOrdineAlfabetico_SenzaBadareAMaiuscoleEAccenti()
    {
        var squat = _db.Esercizio("Squat");
        foreach (string nome in new[] { "squat parallelo", "Èlite", "affondi", "Zavorra" }) Archivio.CreaEsercizio(squat with { Nome = nome });

        Assert.Equal(new[] { "affondi", "Èlite", "Panca piana", "Salto (CMJ)", "Squat", "squat parallelo", "Stacco da terra",
            "Trazioni alla sbarra", "Zavorra" }, Archivio.Esercizi().Select(e => e.Nome));
    }

    [Fact]
    public void InizializzaDueVolte_NessunDuplicato()
    {
        Archivio.Inizializza();

        Assert.Equal(5, Archivio.Esercizi().Count);
    }

    [Fact]
    public void Atleti_OrdinatiPerCognome()
    {
        Archivio.CreaAtleta("Mario", "Rossi", "Juniores");
        Archivio.CreaAtleta("Anna", "Bianchi", dataNascita: new DateOnly(2005, 3, 14));

        var atleti = Archivio.Atleti();

        Assert.Equal(new[] { "Anna Bianchi", "Mario Rossi" }, atleti.Select(a => a.NomeCompleto));
        Assert.Equal(new DateOnly(2005, 3, 14), atleti[0].DataNascita);
        Assert.Equal("Juniores", atleti[1].Squadra);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AtletaSenzaNome_Errore(string nome)
    {
        var errore = Assert.Throws<ArgumentException>(() => Archivio.CreaAtleta(nome, "Rossi"));

        Assert.Equal("Il nome dell'atleta è obbligatorio.", errore.Message);
    }

    [Fact]
    public void MassaCorporea_RestituisceLUltima()
    {
        long id = Archivio.CreaAtleta("Mario", "Rossi");
        Assert.Null(Archivio.UltimaMassaCorporea(id));

        Archivio.RegistraMassaCorporea(id, new DateTime(2026, 12, 1), 80);
        Archivio.RegistraMassaCorporea(id, new DateTime(2026, 12, 7), 81.5);

        Assert.Equal(81.5, Archivio.UltimaMassaCorporea(id));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(double.NaN)]
    [InlineData(500)]
    public void MassaNonValida_Errore(double kg)
    {
        long id = Archivio.CreaAtleta("Mario", "Rossi");

        var errore = Assert.Throws<ArgumentException>(() => Archivio.RegistraMassaCorporea(id, DateTime.Now, kg));

        Assert.StartsWith("Massa corporea non valida", errore.Message);
    }

    [Fact]
    public void SogliaPerdita_PrimaAtletaEsercizioPoiEsercizioPoiGlobale()
    {
        long id = Archivio.CreaAtleta("Mario", "Rossi");
        var squat = _db.Esercizio("Squat");
        Assert.Equal(0.10, Archivio.SogliaPerdita(id, squat, 0.10));

        Archivio.AggiornaEsercizio(squat with { SogliaPerdita = 0.12 });
        Assert.Equal(0.12, Archivio.SogliaPerdita(id, _db.Esercizio("Squat"), 0.10));

        Archivio.ImpostaSogliaAtletaEsercizio(id, squat.Id, 0.15);
        Assert.Equal(0.15, Archivio.SogliaPerdita(id, _db.Esercizio("Squat"), 0.10));

        Archivio.ImpostaSogliaAtletaEsercizio(id, squat.Id, null);
        Assert.Equal(0.12, Archivio.SogliaPerdita(id, _db.Esercizio("Squat"), 0.10));
    }

    [Fact]
    public void Preferenze_PredefiniteSalvateERilette()
    {
        Assert.Equal(new Preferenze(), Archivio.LeggiPreferenze());

        var nuove = new Preferenze(MetricaPrincipale.VelocitaMedia, 0.2, false, "C:\\prove\\serie.csv");
        Archivio.SalvaPreferenze(nuove);

        Assert.Equal(nuove, Archivio.LeggiPreferenze());
        Archivio.SalvaPreferenze(nuove with { SimulatoreFile = null });
        Assert.Null(Archivio.LeggiPreferenze().SimulatoreFile);
    }

    [Fact]
    public void Preferenze_ValoriNonValidiNelDatabase_SiUsanoIPredefiniti()
    {
        Archivio.ScriviImpostazione("MetricaPrincipale", "7");
        Archivio.ScriviImpostazione("SogliaPerdita", "abc");
        Archivio.ScriviImpostazione("SegnaleAcustico", "forse");

        Assert.Equal(new Preferenze(), Archivio.LeggiPreferenze());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(-0.1)]
    public void SogliaNonValida_Errore(double soglia)
    {
        Assert.Throws<ArgumentException>(() => Archivio.SalvaPreferenze(new Preferenze(SogliaPerdita: soglia)));
    }
}
