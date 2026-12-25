using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Data;

public sealed record Atleta(long Id, string Nome, string Cognome, string? Squadra, DateOnly? DataNascita, string? Note)
{
    public string NomeCompleto => $"{Nome} {Cognome}".Trim();
}

/// <summary>Parametri di un esercizio (specifica §7, §10, §11). Soglia di perdita come frazione, null = globale.</summary>
public sealed record Esercizio(long Id, string Nome, bool ConcentricaVersoAlto, bool IniziaConEccentrica,
    double QuotaMassaCorporea, double MvtMs, double AmpiezzaMinimaMm, double? SogliaPerdita);

/// <summary>
/// Impostazioni generali. SogliaPerdita come frazione (0,10 = 10%); R2Minimo dei profili (§10, §18). ToleranzaProfonditaMm:
/// quanto una ripetizione può scostarsi dalla profondità di riferimento della seduta, quanto la profondità media di un carico o di una sessione può scostarsi dalle altre prima di un avviso, e l'ampiezza
/// proposta per il filtro dei profili (± mm).
/// </summary>
public sealed record Preferenze(MetricaPrincipale Metrica = MetricaPrincipale.Mpv, double SogliaPerdita = 0.10,
    bool SegnaleAcustico = true, string? SimulatoreFile = null, double R2Minimo = 0.9, double ToleranzaProfonditaMm = 25);

/// <summary>Profondità dalla posizione iniziale ammessa (mm, estremi compresi).</summary>
public sealed record IntervalloProfondita(double MinMm, double MaxMm)
{
    public bool Contiene(double mm) => mm >= MinMm && mm <= MaxMm;
}

public enum TipoSessione { Allenamento, Profilo }

public enum StatoSerie { Completa, Interrotta }

/// <summary>Una ripetizione con il suo stato: Perdita come frazione, null se esclusa.</summary>
public sealed record RipetizioneArchiviata(Ripetizione Misure, bool Esclusa, double? Perdita);

/// <summary>Riferimento: "serie", "profilo" (piano 5) oppure "importato". RegistrataIl: ora di fine, solo per le serie acquisite.</summary>
public sealed record SerieDaSalvare(long SessioneId, long EsercizioId, double CaricoKg, StatoSerie Stato,
    string Riferimento, double SogliaUsata, MetricaPrincipale Metrica, IReadOnlyList<Campione> Campioni,
    IReadOnlyList<RipetizioneArchiviata> Ripetizioni, OrigineSerie Origine = OrigineSerie.Acquisita,
    string? FileOrigine = null, string? ImprontaOrigine = null, long? ProfiloId = null, DateTime? RegistrataIl = null);

public sealed record SerieSalvata(long Id, long SessioneId, long EsercizioId, double CaricoKg, int Ordine,
    StatoSerie Stato, string Riferimento, double SogliaUsata, MetricaPrincipale Metrica,
    IReadOnlyList<Campione> Campioni, IReadOnlyList<RipetizioneArchiviata> Ripetizioni,
    OrigineSerie Origine = OrigineSerie.Acquisita, string? FileOrigine = null, long? ProfiloId = null,
    string? Correzioni = null, long? DivisaDa = null);

/// <summary>Da dove viene una serie: acquisita dal sensore, rianalizzata da un file grezzo, copiata da un riepilogo.</summary>
public enum OrigineSerie { Acquisita, ImportataGrezza, ImportataRiepilogo }

/// <summary>Filtri dello storico; A comprende tutto il giorno indicato.</summary>
public sealed record FiltroSessioni(long? AtletaId = null, long? EsercizioId = null, DateTime? Da = null, DateTime? A = null,
    long? SessioneId = null);

public sealed record RiepilogoSessione(long Id, long AtletaId, string NomeAtleta, DateTime DataOra, double MassaCorporeaKg,
    TipoSessione Tipo, string? Note, int NumeroSerie, string Esercizi, bool Importata, double? ZonaMinPercento = null,
    double? ZonaMaxPercento = null);

/// <summary>
/// Migliore: valore più alto della metrica della serie tra le ripetizioni non escluse. Correzioni: una riga per ogni
/// correzione fatta dopo il salvataggio; DivisaDa: Id della serie da cui è nata con una divisione (la prima parte tiene il suo).
/// </summary>
public sealed record RiepilogoSerie(long Id, int Ordine, long EsercizioId, string NomeEsercizio, double CaricoKg,
    StatoSerie Stato, OrigineSerie Origine, MetricaPrincipale Metrica, int RipetizioniValide, double? Migliore,
    string? Correzioni = null, long? DivisaDa = null, int NumeroVideo = 0);

public sealed record MisuraMassa(DateTime Data, double Kg);

/// <summary>Soglie del rilevamento delle ripetizioni (§7) uguali per tutti gli esercizi.</summary>
public sealed record ImpostazioniRilevamento(double DurataMinimaS = 0.15, double SogliaVelocitaMs = 0.05,
    double FermoFineFaseS = 0.10);

/// <summary>
/// Profilo carico-velocità con il forza-velocità ricavato dalla stessa sessione (se calcolabile). Data = misura.
/// Profondita: se il profilo è stato creato solo con le ripetizioni entro questo intervallo.
/// </summary>
public sealed record ProfiloSalvato(long Id, long AtletaId, long EsercizioId, DateTime Data, long? SessioneId,
    ErgoSpeed.Analysis.Profili.ProfiloCaricoVelocita CaricoVelocita, ErgoSpeed.Analysis.Profili.ProfiloForzaVelocita? ForzaVelocita,
    IntervalloProfondita? Profondita = null)
{
    /// <summary>Poco affidabile se l'R² carico-velocità o quello forza-velocità (quando c'è) è sotto la soglia.</summary>
    public bool PocoAffidabile(double r2Minimo) =>
        !(CaricoVelocita.R2 >= r2Minimo) || ForzaVelocita is { } fv && !(fv.R2 >= r2Minimo);
}

/// <summary>Sessione con abbastanza carichi distinti di un esercizio per crearne il profilo.</summary>
public sealed record SessionePerProfilo(long SessioneId, DateTime DataOra, TipoSessione Tipo, int Carichi, bool ConProfilo);
