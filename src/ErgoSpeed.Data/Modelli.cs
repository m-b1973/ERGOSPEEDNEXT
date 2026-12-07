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

/// <summary>Riferimento: "serie" oppure "profilo" (con l'id del profilo dal piano 4).</summary>
public sealed record SerieDaSalvare(long SessioneId, long EsercizioId, double CaricoKg, StatoSerie Stato,
    string Riferimento, double SogliaUsata, MetricaPrincipale Metrica, IReadOnlyList<Campione> Campioni,
    IReadOnlyList<RipetizioneArchiviata> Ripetizioni);

public sealed record SerieSalvata(long Id, long SessioneId, long EsercizioId, double CaricoKg, int Ordine,
    StatoSerie Stato, string Riferimento, double SogliaUsata, MetricaPrincipale Metrica,
    IReadOnlyList<Campione> Campioni, IReadOnlyList<RipetizioneArchiviata> Ripetizioni);
