using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;

namespace ErgoSpeed.Reports;

/// <summary>Una serie salvata con il nome dell'esercizio e i valori riassuntivi dei report.</summary>
public sealed record SerieReport(SerieSalvata Serie, string Esercizio, IReadOnlyList<ContestoMetrica> Contesti)
{
    public IEnumerable<Ripetizione> Valide => Serie.Ripetizioni.Where(r => !r.Esclusa).Select(r => r.Misure);

    public int RipetizioniValide => Serie.Ripetizioni.Count(r => !r.Esclusa);

    /// <summary>Valore più alto della metrica della serie tra le ripetizioni valide; NaN se nessuna lo ha.</summary>
    public double Migliore =>
        Valide.Select(r => r.Valore(Serie.Metrica)).Where(double.IsFinite).DefaultIfEmpty(double.NaN).Max();

    /// <summary>Perdita dell'ultima ripetizione valida come frazione, 0 se più veloce del riferimento; NaN se manca.</summary>
    public double PerditaFinale =>
        Serie.Ripetizioni.LastOrDefault(r => !r.Esclusa)?.Perdita is { } p ? Math.Max(0, p) : double.NaN;

    /// <summary>Velocità media eccentrica delle ripetizioni valide; NaN se nessuna ha la discesa.</summary>
    public double DiscesaMedia => MisureEccentriche.VelocitaMedia(Valide);
}

public sealed record DatiSessione(RiepilogoSessione Sessione, IReadOnlyList<SerieReport> Serie,
    IReadOnlyList<ProfiliEsercizio> Profili);

/// <summary>
/// Profili di un esercizio dal più vecchio al più recente (almeno uno). Profondita: per carico, delle ripetizioni usate
/// dall'ultimo profilo (vuota se la sessione non c'è più o l'esercizio inizia in salita), con la tolleranza delle Impostazioni.
/// </summary>
public sealed record ProfiliEsercizio(Esercizio Esercizio, IReadOnlyList<ProfiloSalvato> Storia,
    IReadOnlyList<ProfonditaCarico>? Profondita = null, double TolleranzaProfonditaMm = 30)
{
    public ProfiloSalvato Ultimo => Storia[^1];
}

/// <summary>Un profilo con la storia dello stesso esercizio fino a lui (PDF del singolo profilo).</summary>
public sealed record DatiProfilo(Atleta Atleta, ProfiliEsercizio Profilo, DateTime Generato);

public sealed record DatiAtleta(Atleta Atleta, double? MassaCorporeaKg, IReadOnlyList<ProfiliEsercizio> Esercizi,
    DateTime Generato);

/// <summary>Una riga del foglio Profili dell'Excel.</summary>
public sealed record RigaProfiloReport(string Atleta, string Esercizio, ProfiloSalvato Profilo);

/// <summary>Legge dall'archivio i dati dei report (§14).</summary>
public static class LetturaReport
{
    /// <summary>
    /// La sessione con le serie in ordine (senza i campioni grezzi, che i report non usano); con esercizioId solo le serie
    /// di quell'esercizio.
    /// </summary>
    public static DatiSessione Sessione(Archivio archivio, long sessioneId, long? esercizioId = null)
    {
        var sessione = archivio.LeggiSessione(sessioneId);
        var esercizi = archivio.Esercizi().ToDictionary(e => e.Id);
        var serie = archivio.SerieDellaSessione(sessioneId)
            .Where(s => esercizioId is null || s.EsercizioId == esercizioId)
            .OrderBy(s => s.Ordine)
            .Select(s =>
            {
                var salvata = archivio.LeggiSerie(s.Id, conCampioni: false);
                var profilo = archivio.UltimoProfilo(sessione.AtletaId, s.EsercizioId)?.CaricoVelocita;
                double mvt = esercizi.TryGetValue(s.EsercizioId, out var e) ? e.MvtMs : double.NaN;
                return new SerieReport(salvata, s.NomeEsercizio,
                    ContestiMetriche.DellaSerie(salvata, sessione.MassaCorporeaKg, profilo, mvt));
            })
            .ToList();
        var profili = archivio.ProfiliDellaSessione(sessioneId)
            .Where(p => esercizioId is null || p.EsercizioId == esercizioId)
            .Select(p => Storia(archivio, p, esercizi))
            .OfType<ProfiliEsercizio>()
            .ToList();
        return new DatiSessione(sessione, serie, profili);
    }

    /// <summary>Il profilo con la storia dell'atleta per quell'esercizio fino a lui compreso; KeyNotFoundException se manca.</summary>
    public static DatiProfilo Profilo(Archivio archivio, long profiloId, DateTime adesso)
    {
        var profilo = archivio.LeggiProfilo(profiloId) ?? throw new KeyNotFoundException($"Profilo {profiloId} non trovato.");
        var atleta = archivio.Atleti().First(a => a.Id == profilo.AtletaId);
        var storia = Storia(archivio, profilo, archivio.Esercizi().ToDictionary(e => e.Id))
                     ?? throw new KeyNotFoundException("Esercizio del profilo non trovato.");
        return new DatiProfilo(atleta, storia, adesso);
    }

    /// <summary>Profili dello stesso atleta ed esercizio fino a p compreso (ordine Data, poi Id); null se l'esercizio non c'è.</summary>
    private static ProfiliEsercizio? Storia(Archivio archivio, ProfiloSalvato p, IReadOnlyDictionary<long, Esercizio> esercizi) =>
        esercizi.TryGetValue(p.EsercizioId, out var esercizio)
            ? ConProfondita(archivio, new ProfiliEsercizio(esercizio, archivio.Profili(p.AtletaId, p.EsercizioId)
                .Where(x => x.Data < p.Data || (x.Data == p.Data && x.Id <= p.Id))
                .OrderBy(x => x.Data).ThenBy(x => x.Id).ToList()))
            : null;

    /// <summary>Aggiunge la profondità per carico dell'ultimo profilo, dalle serie della sua sessione (filtro compreso).</summary>
    private static ProfiliEsercizio ConProfondita(Archivio archivio, ProfiliEsercizio g)
    {
        var p = g.Ultimo;
        if (p.SessioneId is not { } sessione) return g;
        var serie = archivio.SerieDellaSessione(sessione).Where(s => s.EsercizioId == p.EsercizioId)
            .Select(s => archivio.LeggiSerie(s.Id, conCampioni: false))
            .Select(s => new SeriePerProfilo(s.CaricoKg, s.Ripetizioni)).ToList();
        return g with
        {
            Profondita = ControlloProfondita.PerCarico(serie, p.Profondita),
            TolleranzaProfonditaMm = archivio.LeggiPreferenze().ToleranzaProfonditaMm,
        };
    }

    /// <summary>Le sessioni dei filtri dello Storico dalla più vecchia, senza limite di numero.</summary>
    public static IReadOnlyList<DatiSessione> Sessioni(Archivio archivio, FiltroSessioni filtro) =>
        archivio.Sessioni(filtro)
            .OrderBy(s => s.DataOra).ThenBy(s => s.Id)
            .Select(s => Sessione(archivio, s.Id, filtro.EsercizioId))
            .ToList();

    /// <summary>Tutti i profili degli atleti e degli esercizi presenti nelle sessioni, dal più vecchio.</summary>
    public static IReadOnlyList<RigaProfiloReport> Profili(Archivio archivio, IEnumerable<DatiSessione> sessioni)
    {
        var coppie = sessioni
            .SelectMany(s => s.Serie.Select(x => (s.Sessione.AtletaId, s.Sessione.NomeAtleta, x.Serie.EsercizioId, x.Esercizio)))
            .Distinct()
            .OrderBy(c => c.NomeAtleta, StringComparer.CurrentCulture)
            .ThenBy(c => c.Esercizio, StringComparer.CurrentCulture);
        return coppie
            .SelectMany(c => archivio.Profili(c.AtletaId, c.EsercizioId)
                .OrderBy(p => p.Data).ThenBy(p => p.Id)
                .Select(p => new RigaProfiloReport(c.NomeAtleta, c.Esercizio, p)))
            .ToList();
    }

    /// <summary>I profili dell'atleta raggruppati per esercizio, con l'ultima massa corporea registrata.</summary>
    public static DatiAtleta Atleta(Archivio archivio, long atletaId, DateTime adesso)
    {
        var atleta = archivio.Atleti().FirstOrDefault(a => a.Id == atletaId)
                     ?? throw new KeyNotFoundException($"Atleta {atletaId} non trovato.");
        var esercizi = archivio.Esercizi().ToDictionary(e => e.Id);
        var gruppi = archivio.UltimiProfili(atletaId)
            .Where(p => esercizi.ContainsKey(p.EsercizioId))
            .Select(p => ConProfondita(archivio, new ProfiliEsercizio(esercizi[p.EsercizioId],
                archivio.Profili(atletaId, p.EsercizioId).OrderBy(x => x.Data).ThenBy(x => x.Id).ToList())))
            .OrderBy(g => g.Esercizio.Nome, StringComparer.CurrentCulture)
            .ToList();
        return new DatiAtleta(atleta, archivio.UltimaMassaCorporea(atletaId), gruppi, adesso);
    }
}
