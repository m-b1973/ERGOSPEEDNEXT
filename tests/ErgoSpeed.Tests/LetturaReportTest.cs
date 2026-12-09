using ErgoSpeed.Data;
using ErgoSpeed.Reports;
using ErgoSpeed.Tests.Supporto;
using static ErgoSpeed.Tests.Supporto.DatiReportProva;

namespace ErgoSpeed.Tests;

public sealed class LetturaReportTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();
    private readonly long _atleta;
    private readonly long _sessione;

    public LetturaReportTest()
    {
        _atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        _sessione = _db.Archivio.CreaSessione(_atleta, new DateTime(2026, 12, 1, 18, 0, 0), 80, TipoSessione.Allenamento);
    }

    public void Dispose() => _db.Dispose();

    private long Squat => _db.Esercizio("Squat").Id;
    private long Panca => _db.Esercizio("Panca piana").Id;

    [Fact]
    public void Sessione_SerieInOrdineConMiglioreEPerditaSenzaLeEscluse()
    {
        Serie(_db.Archivio, _sessione, Squat, 60, (Rip(1, 1.0, 0.9), false, 0.0), (Rip(2, 1.2, 1.0), true, null),
            (Rip(3, 0.9, 0.8), false, 0.10));
        Serie(_db.Archivio, _sessione, Panca, 40, (Rip(1, 0.7, 0.6, discesaMs: null), false, -0.02));

        var dati = LetturaReport.Sessione(_db.Archivio, _sessione);

        Assert.Equal("Mario Rossi", dati.Sessione.NomeAtleta);
        Assert.Equal(new[] { "Squat", "Panca piana" }, dati.Serie.Select(s => s.Esercizio));
        var squat = dati.Serie[0];
        Assert.Equal(2, squat.RipetizioniValide);
        Assert.Equal(1.0, squat.Migliore, 9);
        Assert.Equal(0.10, squat.PerditaFinale, 9);
        Assert.Equal(0.6, squat.DiscesaMedia, 9);
        Assert.Equal(0, dati.Serie[1].PerditaFinale);
        Assert.True(double.IsNaN(dati.Serie[1].DiscesaMedia));
    }

    [Fact]
    public void Sessione_NonCaricaICampioniGrezzi()
    {
        long id = Serie(_db.Archivio, _sessione, Squat, 60, (Rip(1, 1.0, 0.9), false, 0.0));

        var serie = LetturaReport.Sessione(_db.Archivio, _sessione).Serie.Single();

        Assert.Empty(serie.Serie.Campioni);
        Assert.Single(serie.Serie.Ripetizioni);
        Assert.Equal(2, _db.Archivio.LeggiSerie(id).Campioni.Count);
    }

    [Fact]
    public void Sessione_SenzaMpv_MiglioreNaN()
    {
        Serie(_db.Archivio, _sessione, Squat, 60, (RipDaRiepilogo(1, 0.9), false, null));

        var serie = LetturaReport.Sessione(_db.Archivio, _sessione).Serie.Single();

        Assert.True(double.IsNaN(serie.Migliore));
        Assert.True(double.IsNaN(serie.PerditaFinale));
    }

    [Fact]
    public void Sessioni_DallaPiuVecchiaConLeSoleSerieDellEsercizioFiltrato()
    {
        long seconda = _db.Archivio.CreaSessione(_atleta, new DateTime(2026, 12, 3, 18, 0, 0), 80, TipoSessione.Allenamento);
        Serie(_db.Archivio, seconda, Squat, 70, (Rip(1, 0.9, 0.8), false, 0.0));
        Serie(_db.Archivio, _sessione, Squat, 60, (Rip(1, 1.0, 0.9), false, 0.0));
        Serie(_db.Archivio, _sessione, Panca, 40, (Rip(1, 0.7, 0.6), false, 0.0));

        var dati = LetturaReport.Sessioni(_db.Archivio, new FiltroSessioni(AtletaId: _atleta, EsercizioId: Squat));

        Assert.Equal(new[] { _sessione, seconda }, dati.Select(d => d.Sessione.Id));
        Assert.All(dati, d => Assert.All(d.Serie, s => Assert.Equal("Squat", s.Esercizio)));
    }

    [Fact]
    public void Sessioni_PiuDiCinquecento_TutteEsportate()
    {
        for (int i = 0; i < 501; i++)
            _db.Archivio.CreaSessione(_atleta, new DateTime(2025, 1, 1).AddHours(i), 80, TipoSessione.Allenamento);

        var dati = LetturaReport.Sessioni(_db.Archivio, new FiltroSessioni(AtletaId: _atleta));

        Assert.Equal(502, dati.Count);
    }

    [Fact]
    public void Profili_DegliAtletiEdEserciziEsportatiDalPiuVecchio()
    {
        Serie(_db.Archivio, _sessione, Squat, 60, (Rip(1, 1.0, 0.9), false, 0.0));
        Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 12, 5), 0.1);
        Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 11, 1));
        Profilo(_db.Archivio, _atleta, Panca, new DateTime(2026, 11, 2));

        var righe = LetturaReport.Profili(_db.Archivio, [LetturaReport.Sessione(_db.Archivio, _sessione)]);

        Assert.Equal(new[] { new DateTime(2026, 11, 1), new DateTime(2026, 12, 5) }, righe.Select(r => r.Profilo.Data));
        Assert.All(righe, r => Assert.Equal(("Mario Rossi", "Squat"), (r.Atleta, r.Esercizio)));
    }

    [Fact]
    public void Atleta_ProfiliPerEsercizioInOrdineAlfabeticoEDalPiuVecchio()
    {
        // la sessione del costruttore registra 80 kg il 1/12: conta la misura più recente
        _db.Archivio.RegistraMassaCorporea(_atleta, new DateTime(2026, 12, 2), 81.5);
        Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 12, 5), 0.1);
        Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 12, 1));
        Profilo(_db.Archivio, _atleta, Panca, new DateTime(2026, 12, 3));

        var dati = LetturaReport.Atleta(_db.Archivio, _atleta, new DateTime(2026, 12, 9, 10, 0, 0));

        Assert.Equal("Mario Rossi", dati.Atleta.NomeCompleto);
        Assert.Equal(81.5, dati.MassaCorporeaKg);
        Assert.Equal(new[] { "Panca piana", "Squat" }, dati.Esercizi.Select(e => e.Esercizio.Nome));
        var squat = dati.Esercizi[1];
        Assert.Equal(new[] { new DateTime(2026, 12, 1), new DateTime(2026, 12, 5) }, squat.Storia.Select(p => p.Data));
        Assert.Equal(220, squat.Ultimo.CaricoVelocita.UnoRmKg, 6);
    }

    [Fact]
    public void Atleta_SenzaProfili_NessunEsercizio()
    {
        var dati = LetturaReport.Atleta(_db.Archivio, _atleta, DateTime.Now);

        Assert.Empty(dati.Esercizi);
        Assert.Equal(80, dati.MassaCorporeaKg);
    }

    [Fact]
    public void Sessione_ProfiliCreatiDaQuellaSessione_ConLaStoriaFinoAlProfilo()
    {
        var altra = _db.Archivio.CreaSessione(_atleta, new DateTime(2026, 11, 1, 18, 0, 0), 80, TipoSessione.Profilo);
        Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 11, 1), sessione: altra);
        long squat = Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 12, 1), 0.1, sessione: _sessione);
        long panca = Profilo(_db.Archivio, _atleta, Panca, new DateTime(2026, 12, 1), sessione: _sessione);
        Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 12, 1), 0.2); // creato dopo, stessa data: non entra

        var dati = LetturaReport.Sessione(_db.Archivio, _sessione);

        Assert.Equal(["Panca piana", "Squat"], dati.Profili.Select(p => p.Esercizio.Nome).Order().ToArray());
        var storiaSquat = dati.Profili.Single(p => p.Esercizio.Nome == "Squat").Storia;
        Assert.Equal(2, storiaSquat.Count);
        Assert.Equal(squat, storiaSquat[^1].Id);
        Assert.Equal(panca, dati.Profili.Single(p => p.Esercizio.Nome == "Panca piana").Ultimo.Id);
    }

    [Fact]
    public void Sessione_SenzaProfiliOConProfiloEliminato_ElencoVuoto()
    {
        long id = Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 12, 1), sessione: _sessione);
        _db.Archivio.EliminaProfilo(id);

        Assert.Empty(LetturaReport.Sessione(_db.Archivio, _sessione).Profili);
    }

    [Fact]
    public void Sessione_FiltrataPerEsercizio_SoloIlSuoProfilo()
    {
        Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 12, 1), sessione: _sessione);
        Profilo(_db.Archivio, _atleta, Panca, new DateTime(2026, 12, 1), sessione: _sessione);

        var dati = LetturaReport.Sessione(_db.Archivio, _sessione, Squat);

        Assert.Equal("Squat", dati.Profili.Single().Esercizio.Nome);
    }

    [Fact]
    public void Profilo_StoriaFinoAQuelProfiloEAtleta()
    {
        Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 11, 1));
        long scelto = Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 12, 1), 0.1);
        Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 12, 5), 0.2);

        var dati = LetturaReport.Profilo(_db.Archivio, scelto, new DateTime(2026, 12, 9));

        Assert.Equal("Mario Rossi", dati.Atleta.NomeCompleto);
        Assert.Equal(2, dati.Profilo.Storia.Count);
        Assert.Equal(scelto, dati.Profilo.Ultimo.Id);
        Assert.Throws<KeyNotFoundException>(() => LetturaReport.Profilo(_db.Archivio, 9999, DateTime.Now));
    }
}
