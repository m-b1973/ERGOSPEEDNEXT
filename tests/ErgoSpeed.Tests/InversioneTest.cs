using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.Data;
using ErgoSpeed.Tests.Supporto;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.Tests;

/// <summary>Il tempo al picco di V parte dall'inversione; tutte le altre misure dalla soglia di 0,05 m/s.</summary>
public sealed class InversioneTest
{
    private static readonly ParametriRilevamento Squat = new();

    // discesa fino a 2,0 s, poi si risale a 0,03 m/s (sotto la soglia) senza mai fermarsi, e a 3,0 s comincia la salita vera
    private static List<Campione> ConRisalitaLenta() => SegnaliSintetici.DaFunzione(t => t switch
    {
        < 1 => 1000,
        < 2 => 700 + 300 * Math.Cos(Math.PI * (t - 1)),
        < 3 => 400 + 30 * (t - 2),
        < 3.6 => 430 + 285 * (1 - Math.Cos(Math.PI * (t - 3) / 0.6)),
        _ => 1000,
    }, 4.6);

    private static Ripetizione Una(List<Campione> campioni, ParametriRilevamento? p = null) =>
        Assert.Single(AnalisiSerie.Analizza(campioni, p ?? Squat, 100));

    private static double Valore(string id, Ripetizione r) => CatalogoMetriche.DiRipetizione.Single(m => m.Id == id)
        .Valore!(new ContestoMetrica(r, 80, null, double.NaN, double.NaN, MetricaPrincipale.Mpv));

    [Fact]
    public void TempoAlPicco_ParteDallInversione_NonDallaSoglia()
    {
        var r = Una(ConRisalitaLenta());

        // inversione a 2,0 s, picco a 3,3 s
        Assert.InRange(r.TempoAlPiccoS, 1.25, 1.35);
        Assert.InRange(r.Concentrica.TempoAlPiccoS, 0.2, 0.4);
        Assert.Equal(r.Concentrica.TempoAlPiccoS + r.AnticipoInversioneS, r.TempoAlPiccoS, 9);
        Assert.Equal(r.TempoAlPiccoS, Valore("tempo_picco_v", r), 9);
    }

    [Fact]
    public void AllInversioneLaVelocitaCambiaSegno()
    {
        var campioni = ConRisalitaLenta();
        var s = ElaborazioneSegnale.Elabora(campioni);
        var r = Una(campioni);

        int i = (int)Math.Round((r.Concentrica.InizioS - r.AnticipoInversioneS - s.T0) * s.Fs);

        Assert.True(s.VelocitaMs[i] > 0);
        Assert.True(s.VelocitaMs[i - 1] <= 0);
    }

    [Fact]
    public void AccelerazioneMediaEAltreMisure_RestanoDallaSoglia()
    {
        var r = Una(ConRisalitaLenta());

        Assert.Equal(r.Concentrica.VelocitaPiccoMs / r.Concentrica.TempoAlPiccoS, Valore("acc_media", r), 9);
        Assert.InRange(r.Concentrica.DurataS, 0.5, 0.65);
        Assert.InRange(r.Propulsiva.MpvMs, 0.8, 1.4);
    }

    [Fact]
    public void FiloMontatoAlContrario_StessoAnticipo()
    {
        var dritto = Una(ConRisalitaLenta());
        var capovolto = Una(ConRisalitaLenta().Select(c => new Campione(c.TempoS, 2000 - c.PosizioneMm)).ToList(),
            Squat with { ConcentricaVersoAlto = false });

        Assert.Equal(dritto.AnticipoInversioneS, capovolto.AnticipoInversioneS, 3);
    }

    [Fact]
    public void EserciziCheInizianoInSalita_SenzaInversione_TempoDallaSoglia()
    {
        var stacco = Squat with { IniziaConEccentrica = false };
        var campioni = new Traiettoria(100).Fermo(1).VaiA(700, 0.8).Fermo(0.5).VaiA(100, 1).Fermo(2).VaiA(700, 0.8).Fermo(0.5).VaiA(100, 1).Fermo(1).Campioni();

        var r = AnalisiSerie.Analizza(campioni, stacco, 100);

        Assert.Equal(2, r.Count);
        Assert.All(r, x => Assert.Equal(x.Concentrica.TempoAlPiccoS, x.TempoAlPiccoS));
    }

    [Fact]
    public void Salto_AccorciatoAlloStacco_TieneLAnticipo()
    {
        var salti = AnalisiSerie.Analizza(DallaPosizioneInizialeTest.Salti(), Squat, 100);

        Assert.NotEmpty(salti);
        Assert.All(salti, r => Assert.True(r.AnticipoInversioneS > 0));
    }

    [Fact]
    public void Archivio_SalvaERilegge_ERicalcolaLeSerieVecchie()
    {
        using var db = new DatabaseTemporaneo();
        long atleta = db.Archivio.CreaAtleta("Mario", "Rossi");
        long sessione = db.Archivio.CreaSessione(atleta, new DateTime(2026, 12, 1), 80, TipoSessione.Allenamento);
        var campioni = ConRisalitaLenta();
        var r = Una(campioni);
        long id = db.Archivio.SalvaSerie(new SerieDaSalvare(sessione, db.Esercizio("Squat").Id, 20, StatoSerie.Completa, "serie", 0.1,
            MetricaPrincipale.Mpv, campioni, [new RipetizioneArchiviata(r, false, 0)]));
        long importata = db.Archivio.SalvaSerie(new SerieDaSalvare(sessione, db.Esercizio("Squat").Id, 20, StatoSerie.Completa, "importato",
            0.1, MetricaPrincipale.VelocitaMedia, [], [new RipetizioneArchiviata(DatiReportProva.RipDaRiepilogo(1, 0.8), false, null)],
            OrigineSerie.ImportataRiepilogo));
        Assert.Equal(r.TempoAlPiccoS, db.Archivio.LeggiSerie(id).Ripetizioni[0].Misure.TempoAlPiccoS, 9);
        // com'era nella 1.0.27
        using (var c = new SqliteConnection($"Data Source={db.Archivio.PercorsoDb};Pooling=False"))
        {
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = ArchivioMetricheEsteseTest.TogliMigrazione13 + "UPDATE Ripetizione SET ConVelocitaMediaMs = ConVelocitaMediaMs + 0.004, EccVelocitaMediaMs = EccVelocitaMediaMs + 0.004; PRAGMA user_version = 12";
            cmd.ExecuteNonQuery();
        }

        db.Archivio.Inizializza();

        var letta = db.Archivio.LeggiSerie(id).Ripetizioni[0].Misure;
        Assert.Equal(r.TempoAlPiccoS, letta.TempoAlPiccoS, 6);
        Assert.Equal(r.Propulsiva.MpvMs, letta.Propulsiva.MpvMs, 9);
        Assert.Equal(r.Concentrica.VelocitaMediaMs, letta.Concentrica.VelocitaMediaMs, 9);
        Assert.Equal(letta.Concentrica.AmpiezzaMm / 1000 / letta.Concentrica.DurataS, letta.Concentrica.VelocitaMediaMs, 9);
        Assert.Equal(r.Eccentrica!.VelocitaMediaMs, letta.Eccentrica!.VelocitaMediaMs, 9);
        var senzaCampioni = db.Archivio.LeggiSerie(importata).Ripetizioni[0].Misure; // resta il tempo del file importato
        Assert.Equal(DatiReportProva.RipDaRiepilogo(1, 0.8).Concentrica.VelocitaMediaMs + 0.004, senzaCampioni.Concentrica.VelocitaMediaMs, 9);
        Assert.Equal(senzaCampioni.Concentrica.TempoAlPiccoS, senzaCampioni.TempoAlPiccoS);
    }
}
