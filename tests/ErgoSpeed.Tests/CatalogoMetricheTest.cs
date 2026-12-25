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
        Assert.False(string.IsNullOrWhiteSpace(tutte.Single(m => m.Id == "potenza_media_spinta").Affidabilita));
        Assert.All(Enum.GetValues<GruppoMetrica>(), g => Assert.Contains(tutte, m => m.Gruppo == g));
    }

    [Fact]
    public void Valori_LettiDallaRipetizione()
    {
        var c = new ContestoMetrica(Squat, 80, 0.12, 55, 4, MetricaPrincipale.Mpv);

        Assert.Equal(Squat.Propulsiva.MpvMs, Valore("mpv", c));
        Assert.Equal(Squat.Concentrica.VelocitaMediaMs, Valore("v_media", c));
        Assert.Equal(Squat.Concentrica.VelocitaPiccoMs / Squat.Concentrica.TempoAlPiccoS, Valore("acc_media", c), 9);
        Assert.Equal(Squat.DinamicaConcentrica!.AccelerazioneMediaMs2, Valore("acc_media", c), 9);
        Assert.Equal(12, Valore("perdita", c), 9);
        Assert.Equal(55, Valore("percentuale_1rm", c));
        Assert.Equal(MisureRipetizione.TempoSottoTensione(Squat), Valore("tempo_sotto_tensione", c));
    }

    [Fact]
    public void SpostamentiDallaPosizioneIniziale_LettiDallaRipetizione()
    {
        var salto = AnalisiSerie.Analizza(DallaPosizioneInizialeTest.Salti(), new ParametriRilevamento(), 100)[1];
        var c = new ContestoMetrica(salto, 80, null, double.NaN, double.NaN, MetricaPrincipale.Mpv);

        Assert.Equal(salto.EccentricoDaInizialeMm, Valore("da_iniziale_ecc", c));
        Assert.Equal(Valore("ampiezza_ecc", c), Valore("da_iniziale_ecc", c) + Valore("parziale_ecc", c), 6);
        Assert.Equal(salto.ConcentricoOltreInizialeMm, Valore("oltre_iniziale", c));
    }

    [Fact]
    public void SenzaDiscesaSenzaDinamicaESenzaMassa_ValoriAssenti()
    {
        var importata = new Ripetizione(1, Squat.Concentrica, Squat.Propulsiva, null);
        var c = new ContestoMetrica(importata, 0, null, double.NaN, double.NaN, MetricaPrincipale.Mpv);

        Assert.True(double.IsNaN(Valore("v_media_ecc", c)));
        // l'accelerazione media viene da V picco e tempo al picco: c'è anche nelle serie importate
        Assert.Equal(Squat.Concentrica.VelocitaPiccoMs / Squat.Concentrica.TempoAlPiccoS, Valore("acc_media", c), 9);
        Assert.True(double.IsNaN(Valore("perdita", c)));
    }

    [Fact]
    public void Principali_ColonneDelPdf()
    {
        Assert.Equal(
            new[] { "mpv", "v_media", "v_picco", "tempo_picco_v", "spazio_picco_v", "acc_media", "ampiezza", "da_iniziale_ecc", "ampiezza_ecc", "durata",
                    "percentuale_propulsiva", "potenza_media_spinta", "perdita", "durata_ecc", "v_media_ecc", "v_picco_ecc",
                    "rapporto_ecc_conc" }.Order(),
            CatalogoMetriche.Principali.Select(m => m.Id).Order());
        Assert.Equal("Potenza media di spinta (W)", CatalogoMetriche.Tutte.Single(m => m.Id == "potenza_media_spinta").Intestazione);
    }

    [Fact]
    public void Nomi_DiconoLaFase()
    {
        string Nome(string id) => CatalogoMetriche.Tutte.Single(m => m.Id == id).Intestazione;

        Assert.Equal("Spostamento concentrico (mm)", Nome("ampiezza"));
        Assert.Equal("Spostamento eccentrico totale (mm)", Nome("ampiezza_ecc"));
        Assert.Equal("Spostamento eccentrico dalla posizione iniziale (mm)", Nome("da_iniziale_ecc"));
        Assert.Equal("Spostamento eccentrico parziale (mm)", Nome("parziale_ecc"));
        Assert.Equal("Spostamento concentrico oltre la posizione iniziale (mm)", Nome("oltre_iniziale"));
        Assert.Equal("Durata concentrica (s)", Nome("durata"));
        Assert.Equal("V media eccentrica (m/s)", Nome("v_media_ecc"));
        Assert.Equal("Tempo al picco di V in concentrica (s)", Nome("tempo_picco_v"));
        Assert.All(CatalogoMetriche.Tutte, m => Assert.DoesNotContain("mpiezza",
            m.Nome + m.Spiegazione + m.Dettagli + m.Formula + m.ComeLeggere));
    }

    [Fact]
    public void Cerca_SenzaMaiuscoleNeAccenti()
    {
        Assert.Contains(CatalogoMetriche.Cerca("mpv"), m => m.Id == "mpv");
        Assert.Contains(CatalogoMetriche.Cerca("velocita"), m => m.Id == "v_media");
        Assert.Equal(CatalogoMetriche.Tutte.Count, CatalogoMetriche.Cerca("  ").Count());
    }

    [Fact]
    public void Ridondanti_NonCiSono()
    {
        // verificate su dati veri: forza media della fase = peso del carico, lavoro = peso × ampiezza,
        // potenza media della fase = peso × V media, impulso = peso × durata, potenza di picco di spinta = potenza massima,
        // media di accelerazione = V picco ÷ tempo al picco
        // l'accelerazione media (V picco ÷ tempo al picco) è tornata il 23/12/2026 su richiesta dell'utente, come acc_media
        string[] tolte = ["forza_media", "potenza_media", "lavoro", "impulso", "potenza_picco_spinta",
                          "forza_media_kg", "potenza_media_kg", "lavoro_kg",
                          // 17/12/2026: durata propulsiva = percentuale × durata; forza media di spinta = peso del sistema
                          // quando la spinta è tutta la salita
                          "durata_propulsiva", "forza_media_spinta"];
        var id = CatalogoMetriche.Tutte.Select(m => m.Id).ToHashSet();

        Assert.All(tolte, t => { Assert.DoesNotContain(t, id); Assert.DoesNotContain(t + "_ecc", id); });
        Assert.DoesNotContain("acc_media_ecc", id);
    }

    [Fact]
    public void PocoAffidabiliConLEncoderAFilo_NonCiSono()
    {
        // 20/12/2026, scelta dell'utente: dipendono più dal filtro che dal gesto (letteratura e prova su 31 ripetizioni vere)
        string[] tolte = ["rfd", "rfd_ecc", "acc_max", "acc_max_ecc", "tempo_acc_max", "tempo_acc_max_ecc", "spazio_acc_max",
                          "spazio_acc_max_ecc", "tempo_forza_max", "tempo_forza_max_ecc", "spazio_forza_max", "spazio_forza_max_ecc",
                          "tempo_potenza_max", "tempo_potenza_max_ecc", "spazio_potenza_max", "spazio_potenza_max_ecc",
                          "tempo_picco_v_ecc",
                          // 23/12/2026, scelta dell'utente: un solo istante, dalla derivata seconda della posizione
                          "forza_max", "forza_max_ecc", "potenza_max", "potenza_max_ecc", "forza_max_kg", "potenza_max_kg"];
        var id = CatalogoMetriche.Tutte.Select(m => m.Id).ToHashSet();

        Assert.All(tolte, t => Assert.DoesNotContain(t, id));
        // quelle che restano ci sono ancora, e nessun testo rimanda a una metrica tolta
        Assert.All(new[] { "potenza_media_spinta", "tempo_picco_v", "spazio_picco_v", "spazio_picco_v_ecc", "acc_media" },
            t => Assert.Contains(t, id));
        // nei profili F0 e Pmax sono forza e potenza massime teoriche: restano
        Assert.All(CatalogoMetriche.Tutte.Where(m => m.Gruppo != GruppoMetrica.Profili), m => Assert.All(
            new[] { "RFD", "ccelerazione massima", "orza massima", "otenza massima", "N/kg", "W/kg" },
            t => Assert.DoesNotContain(t, string.Join(" ", m.Nome, m.Spiegazione, m.Formula, m.ComeLeggere, m.Dettagli, m.Esempio, m.Affidabilita))));
    }

    [Fact]
    public void VelocitaDellaSalita_VMediaSempre_MpvSoloSeEMetricaPrincipale()
    {
        var mpv = new ContestoMetrica(Squat, 80, null, double.NaN, double.NaN, MetricaPrincipale.Mpv);
        var media = mpv with { Metrica = MetricaPrincipale.VelocitaMedia };
        var vMedia = CatalogoMetriche.Tutte.Single(m => m.Id == "v_media");
        var mpvDef = CatalogoMetriche.Tutte.Single(m => m.Id == "mpv");

        Assert.Equal(Squat.Propulsiva.MpvMs, Valore("mpv", mpv));
        Assert.Equal(Squat.Concentrica.VelocitaMediaMs, Valore("v_media", mpv));
        Assert.Equal(Squat.Concentrica.VelocitaMediaMs, Valore("v_media", media));
        Assert.True(double.IsNaN(Valore("mpv", media)));
        Assert.True(CatalogoMetriche.Mostrata(vMedia, MetricaPrincipale.Mpv) && CatalogoMetriche.Mostrata(vMedia, MetricaPrincipale.VelocitaMedia));
        Assert.False(CatalogoMetriche.Mostrata(mpvDef, MetricaPrincipale.VelocitaMedia));
        // spazio ÷ tempo, a meno di un campione su mille al secondo
        Assert.Equal(Squat.Concentrica.AmpiezzaMm / 1000 / Squat.Concentrica.DurataS, Valore("v_media", mpv), 2);
    }

    [Fact]
    public void Guida_OgniVoceHaIDettagliESiTrovanoConLaRicerca()
    {
        Assert.All(CatalogoMetriche.Tutte, m => Assert.True(m.Dettagli.Length > 60, m.Id));
        Assert.Contains(CatalogoMetriche.Cerca("butterworth"), m => m.Gruppo == GruppoMetrica.Basi);
        foreach (string parola in new[] { "seduta", "tolleranza", "giallo", "obiettivo" })
            Assert.Contains(CatalogoMetriche.Cerca(parola), m => m.Id == "base_riferimento");
        Assert.Contains(CatalogoMetriche.Cerca("rallentatore"), m => m.Id == "base_video");
        Assert.All(CatalogoMetriche.Tutte.Where(m => m.Gruppo == GruppoMetrica.Basi), m => Assert.Null(m.Valore));
    }

    [Fact]
    public void TestiDiSalitaEDiscesa_ParlanoDellaFaseGiusta()
    {
        foreach (var m in CatalogoMetriche.Tutte)
        {
            bool discesa = m.Id.EndsWith("_ecc", StringComparison.Ordinal);
            string testo = m.Spiegazione + " " + m.ComeLeggere;
            if (discesa)
            {
                Assert.DoesNotContain("in salita", testo, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("partenza", testo, StringComparison.OrdinalIgnoreCase);
            }
            else if (m.Spiegazione.StartsWith("Salita", StringComparison.Ordinal))
                Assert.DoesNotContain("in discesa", testo, StringComparison.OrdinalIgnoreCase);
        }
    }
}

