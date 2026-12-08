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

/// <summary>Impostazioni generali. SogliaPerdita come frazione (0,10 = 10%).</summary>
public sealed record Preferenze(MetricaPrincipale Metrica = MetricaPrincipale.Mpv, double SogliaPerdita = 0.10,
    bool SegnaleAcustico = true, string? SimulatoreFile = null);

public enum TipoSessione { Allenamento, Profilo }

public enum StatoSerie { Completa, Interrotta }

/// <summary>Una ripetizione con il suo stato: Perdita come frazione, null se esclusa.</summary>
public sealed record RipetizioneArchiviata(Ripetizione Misure, bool Esclusa, double? Perdita);

/// <summary>Riferimento: "serie", "profilo" (piano 5) oppure "importato".</summary>
public sealed record SerieDaSalvare(long SessioneId, long EsercizioId, double CaricoKg, StatoSerie Stato,
    string Riferimento, double SogliaUsata, MetricaPrincipale Metrica, IReadOnlyList<Campione> Campioni,
    IReadOnlyList<RipetizioneArchiviata> Ripetizioni, OrigineSerie Origine = OrigineSerie.Acquisita,
    string? FileOrigine = null, string? ImprontaOrigine = null);

public sealed record SerieSalvata(long Id, long SessioneId, long EsercizioId, double CaricoKg, int Ordine,
    StatoSerie Stato, string Riferimento, double SogliaUsata, MetricaPrincipale Metrica,
    IReadOnlyList<Campione> Campioni, IReadOnlyList<RipetizioneArchiviata> Ripetizioni,
    OrigineSerie Origine = OrigineSerie.Acquisita, string? FileOrigine = null);

/// <summary>Da dove viene una serie: acquisita dal sensore, rianalizzata da un file grezzo, copiata da un riepilogo.</summary>
public enum OrigineSerie { Acquisita, ImportataGrezza, ImportataRiepilogo }

/// <summary>Filtri dello storico; A comprende tutto il giorno indicato.</summary>
public sealed record FiltroSessioni(long? AtletaId = null, long? EsercizioId = null, DateTime? Da = null, DateTime? A = null);

public sealed record RiepilogoSessione(long Id, long AtletaId, string NomeAtleta, DateTime DataOra, double MassaCorporeaKg,
    TipoSessione Tipo, string? Note, int NumeroSerie, string Esercizi, bool Importata);

/// <summary>Migliore: valore più alto della metrica della serie tra le ripetizioni non escluse.</summary>
public sealed record RiepilogoSerie(long Id, int Ordine, long EsercizioId, string NomeEsercizio, double CaricoKg,
    StatoSerie Stato, OrigineSerie Origine, MetricaPrincipale Metrica, int RipetizioniValide, double? Migliore);

public sealed record MisuraMassa(DateTime Data, double Kg);

/// <summary>Soglie del rilevamento delle ripetizioni (§7) uguali per tutti gli esercizi.</summary>
public sealed record ImpostazioniRilevamento(double DurataMinimaS = 0.15, double SogliaVelocitaMs = 0.05,
    double FermoFineFaseS = 0.10);
