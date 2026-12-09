using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class CatalogoMetricheTest
{
    private static readonly Ripetizione Squat =
        AnalisiSerie.Analizza(Traiettoria.Squat(1).Campioni(), new ParametriRilevamento(), 100).Single();

    private static double Valore(string id, ContestoMetrica c) =>
        CatalogoMetriche.Tutte.Single(m => m.Id == id).Valore!(c);

    [Fact]
    public void OgniMetrica_HaIdEIntestazioneUniciETestiCompleti()
    {
        var tutte = CatalogoMetriche.Tutte;
        Assert.Equal(tutte.Count, tutte.Select(m => m.Id).Distinct().Count());
        Assert.Equal(tutte.Count, tutte.Select(m => m.Intestazione).Distinct().Count());
        Assert.All(tutte, m => Assert.True(m.Spiegazione.Length > 0 && m.Formula.Length > 0 && m.ComeLeggere.Length > 0, m.Id));
        Assert.All(tutte.Where(m => m.Gruppo is GruppoMetrica.Accelerazione or GruppoMetrica.Forza or GruppoMetrica.Potenza),
            m => Assert.False(string.IsNullOrWhiteSpace(m.Affidabilita)));
        Assert.All(Enum.GetValues<GruppoMetrica>(), g => Assert.Contains(tutte, m => m.Gruppo == g));
    }

    [Fact]
    public void Valori_LettiDallaRipetizione()
    {
        var c = new ContestoMetrica(Squat, 80, 0.12, 55, 4);

        Assert.Equal(Squat.Propulsiva.MpvMs, Valore("mpv", c));
        Assert.Equal(Squat.DinamicaConcentrica!.ForzaMaxN, Valore("forza_max", c));
        Assert.Equal(Squat.DinamicaEccentrica!.LavoroJ, Valore("lavoro_ecc", c));
        Assert.Equal(Squat.DinamicaConcentrica.PotenzaMaxW / 80, Valore("potenza_max_kg", c), 9);
        Assert.Equal(12, Valore("perdita", c), 9);
        Assert.Equal(55, Valore("percentuale_1rm", c));
        Assert.Equal(MisureRipetizione.TempoSottoTensione(Squat), Valore("tempo_sotto_tensione", c));
    }

    [Fact]
    public void SenzaDiscesaSenzaDinamicaESenzaMassa_ValoriAssenti()
    {
        var importata = new Ripetizione(1, Squat.Concentrica, Squat.Propulsiva, null);
        var c = new ContestoMetrica(importata, 0, null, double.NaN, double.NaN);

        Assert.True(double.IsNaN(Valore("v_media_ecc", c)));
        Assert.True(double.IsNaN(Valore("forza_max", c)));
        Assert.True(double.IsNaN(Valore("forza_media_kg", new ContestoMetrica(Squat, 0, null, double.NaN, double.NaN))));
        Assert.True(double.IsNaN(Valore("perdita", c)));
    }

    [Fact]
    public void Principali_ColonneDelPdf()
    {
        Assert.Equal(
            new[] { "mpv", "v_media", "v_picco", "tempo_picco_v", "spazio_picco_v", "forza_max", "ampiezza", "durata",
                    "durata_propulsiva", "potenza_media_spinta", "perdita", "durata_ecc", "v_media_ecc", "v_picco_ecc",
                    "rapporto_ecc_conc" }.Order(),
            CatalogoMetriche.Principali.Select(m => m.Id).Order());
        Assert.Equal("Potenza media di spinta (W)", CatalogoMetriche.Tutte.Single(m => m.Id == "potenza_media_spinta").Intestazione);
    }

    [Fact]
    public void Cerca_SenzaMaiuscoleNeAccenti()
    {
        Assert.Contains(CatalogoMetriche.Cerca("rfd"), m => m.Id == "rfd");
        Assert.Contains(CatalogoMetriche.Cerca("velocita"), m => m.Id == "v_media");
        Assert.Equal(CatalogoMetriche.Tutte.Count, CatalogoMetriche.Cerca("  ").Count());
    }
}
