using System.Globalization;
using ErgoSpeed.Analysis.Ripetizioni;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.Data;

/// <summary>
/// Archivio SQLite (specifica §12). Ogni operazione apre e chiude la propria connessione; le scritture di più tabelle
/// sono in un'unica transazione. Gli errori di validazione sono ArgumentException con messaggio per l'utente.
/// </summary>
public sealed partial class Archivio
{
    private const string FormatoData = "yyyy-MM-dd";
    private const string FormatoDataOra = "yyyy-MM-ddTHH:mm:ss";
    private const string ChiaveMetrica = "MetricaPrincipale";
    private const string ChiaveSoglia = "SogliaPerdita";
    private const string ChiaveSegnale = "SegnaleAcustico";
    private const string ChiaveSimulatore = "SimulatoreFile";
    private const string ChiaveR2 = "R2Minimo";
    private const string ChiaveProfondita = "ToleranzaProfonditaMm";

    private readonly string _stringaConnessione;

    public Archivio(string percorsoDb)
    {
        PercorsoDb = Path.GetFullPath(percorsoDb);
        _stringaConnessione = new SqliteConnectionStringBuilder
        {
            DataSource = PercorsoDb,
            ForeignKeys = true,
            Pooling = false,
            // con il file bloccato da un altro programma meglio un errore subito (e il CSV di emergenza) che 30 s di attesa
            DefaultTimeout = 3,
        }.ToString();
    }

    public string PercorsoDb { get; }

    public static string CartellaPredefinita => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ErgoSpeedNext");

    public static Archivio Predefinito() => new(Path.Combine(CartellaPredefinita, "ergospeed.db"));

    /// <summary>Crea il database se non esiste e applica le migrazioni mancanti.</summary>
    public void Inizializza()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PercorsoDb)!);
        using (var c = Apri()) Migrazioni.Applica(c);
        RicalcolaMetricheEstese();
    }

    /// <summary>Copia coerente del database in un nuovo file (che non deve esistere).</summary>
    public void CopiaIn(string file)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, "VACUUM INTO $file", ("$file", file));
        cmd.ExecuteNonQuery();
    }

    // ---- atleti e massa corporea

    public long CreaAtleta(string nome, string cognome, string? squadra = null, DateOnly? dataNascita = null,
        string? note = null)
    {
        if (string.IsNullOrWhiteSpace(nome)) throw new ArgumentException("Il nome dell'atleta è obbligatorio.");
        using var c = Apri();
        using var cmd = Comando(c, null,
            "INSERT INTO Atleta (Nome, Cognome, Squadra, DataNascita, Note) VALUES ($n, $c, $s, $d, $note) RETURNING Id",
            ("$n", nome.Trim()), ("$c", (cognome ?? "").Trim()), ("$s", Vuoto(squadra)),
            ("$d", dataNascita?.ToString(FormatoData, CultureInfo.InvariantCulture)), ("$note", Vuoto(note)));
        return (long)cmd.ExecuteScalar()!;
    }

    public IReadOnlyList<Atleta> Atleti()
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            "SELECT Id, Nome, Cognome, Squadra, DataNascita, Note FROM Atleta " +
            "ORDER BY Cognome COLLATE NOCASE, Nome COLLATE NOCASE, Id");
        using var r = cmd.ExecuteReader();
        var elenco = new List<Atleta>();
        while (r.Read())
        {
            elenco.Add(new Atleta(r.GetInt64(0), r.GetString(1), r.GetString(2), Testo(r, 3),
                Testo(r, 4) is { } d ? DateOnly.ParseExact(d, FormatoData, CultureInfo.InvariantCulture) : null,
                Testo(r, 5)));
        }
        return elenco;
    }

    public static void ValidaMassa(double kg)
    {
        if (!double.IsFinite(kg) || kg < 1 || kg > 400)
            throw new ArgumentException("Massa corporea non valida: inserire un valore tra 1 e 400 kg.");
    }

    /// <summary>Zona obiettivo in % 1RM (§10): 40 ≤ min &lt; max ≤ 100.</summary>
    public static void ValidaZona(double minPercento, double maxPercento)
    {
        if (!(minPercento >= 40 && maxPercento <= 100 && minPercento < maxPercento))
            throw new ArgumentException("Zona obiettivo non valida: indicare due percentuali dell'1RM tra 40 e 100, la prima più bassa.");
    }

    public void RegistraMassaCorporea(long atletaId, DateTime data, double kg)
    {
        ValidaMassa(kg);
        using var c = Apri();
        InserisciMassa(c, null, atletaId, data, kg);
    }

    public double? UltimaMassaCorporea(long atletaId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            "SELECT Kg FROM MassaCorporea WHERE AtletaId = $a ORDER BY Data DESC, Id DESC LIMIT 1", ("$a", atletaId));
        return cmd.ExecuteScalar() is double kg ? kg : null;
    }

    // ---- esercizi e soglie

    /// <summary>Ordine degli elenchi per nome: senza badare a maiuscole e accenti, che SQLite metterebbe in fondo.</summary>
    private static readonly StringComparer PerNome = StringComparer.Create(CultureInfo.GetCultureInfo("it-IT"), ignoreCase: true);

    /// <summary>Tutti gli esercizi, in ordine alfabetico.</summary>
    public IReadOnlyList<Esercizio> Esercizi()
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            "SELECT Id, Nome, ConcentricaVersoAlto, IniziaConEccentrica, QuotaMassaCorporea, MvtMs, AmpiezzaMinimaMm, " +
            "SogliaPerdita FROM Esercizio");
        using var r = cmd.ExecuteReader();
        var elenco = new List<Esercizio>();
        while (r.Read())
        {
            elenco.Add(new Esercizio(r.GetInt64(0), r.GetString(1), r.GetInt64(2) != 0, r.GetInt64(3) != 0,
                r.GetDouble(4), r.GetDouble(5), r.GetDouble(6), r.IsDBNull(7) ? null : r.GetDouble(7)));
        }
        elenco.Sort((a, b) => PerNome.Compare(a.Nome, b.Nome));
        return elenco;
    }

    public void AggiornaEsercizio(Esercizio e)
    {
        ValidaEsercizio(e);
        using var c = Apri();
        using var cmd = Comando(c, null,
            "UPDATE Esercizio SET Nome = $n, ConcentricaVersoAlto = $cv, IniziaConEccentrica = $ie, " +
            "QuotaMassaCorporea = $q, MvtMs = $mvt, AmpiezzaMinimaMm = $amp, SogliaPerdita = $s WHERE Id = $id",
            ParametriEsercizio(e));
        EseguiConNomeUnico(cmd);
    }

    /// <summary>Nuovo esercizio della libreria; l'Id del parametro viene ignorato.</summary>
    public long CreaEsercizio(Esercizio e)
    {
        ValidaEsercizio(e);
        using var c = Apri();
        using var cmd = Comando(c, null,
            "INSERT INTO Esercizio (Nome, ConcentricaVersoAlto, IniziaConEccentrica, QuotaMassaCorporea, MvtMs, " +
            "AmpiezzaMinimaMm, SogliaPerdita) VALUES ($n, $cv, $ie, $q, $mvt, $amp, $s) RETURNING Id",
            ParametriEsercizio(e));
        return (long)EseguiConNomeUnico(cmd)!;
    }

    private static void ValidaEsercizio(Esercizio e)
    {
        if (string.IsNullOrWhiteSpace(e.Nome)) throw new ArgumentException("Il nome dell'esercizio è obbligatorio.");
        if (!(e.MvtMs > 0 && e.MvtMs < 2)) throw new ArgumentException("MVT non valida: inserire un valore tra 0 e 2 m/s.");
        if (!(e.QuotaMassaCorporea >= 0 && e.QuotaMassaCorporea <= 1))
            throw new ArgumentException("Quota di massa corporea non valida: inserire un valore tra 0% e 100%.");
        if (!(e.AmpiezzaMinimaMm >= 10 && e.AmpiezzaMinimaMm <= 2000))
            throw new ArgumentException("Spostamento minimo non valido: inserire un valore tra 10 e 2000 mm.");
        if (e.SogliaPerdita is { } s) ValidaSoglia(s);
    }

    private static (string, object?)[] ParametriEsercizio(Esercizio e) =>
    [
        ("$n", e.Nome.Trim()), ("$cv", e.ConcentricaVersoAlto), ("$ie", e.IniziaConEccentrica),
        ("$q", e.QuotaMassaCorporea), ("$mvt", e.MvtMs), ("$amp", e.AmpiezzaMinimaMm), ("$s", e.SogliaPerdita), ("$id", e.Id),
    ];

    /// <summary>Il nome è UNIQUE ma confrontato senza maiuscole: si controlla prima, poi si esegue.</summary>
    private static object? EseguiConNomeUnico(SqliteCommand cmd)
    {
        using (var verifica = Comando(cmd.Connection!, null,
                   "SELECT COUNT(*) FROM Esercizio WHERE Nome = $n COLLATE NOCASE AND Id <> $id",
                   ("$n", cmd.Parameters["$n"].Value), ("$id", cmd.Parameters["$id"].Value)))
        {
            if ((long)verifica.ExecuteScalar()! > 0) throw new ArgumentException("Esiste già un esercizio con questo nome.");
        }
        return cmd.ExecuteScalar();
    }

    /// <summary>Soglia di perdita per la coppia atleta-esercizio; null la toglie.</summary>
    public void ImpostaSogliaAtletaEsercizio(long atletaId, long esercizioId, double? soglia)
    {
        using var c = Apri();
        if (soglia is not { } s)
        {
            using var elimina = Comando(c, null,
                "DELETE FROM SogliaAtletaEsercizio WHERE AtletaId = $a AND EsercizioId = $e",
                ("$a", atletaId), ("$e", esercizioId));
            elimina.ExecuteNonQuery();
            return;
        }
        ValidaSoglia(s);
        using var cmd = Comando(c, null,
            "INSERT INTO SogliaAtletaEsercizio (AtletaId, EsercizioId, Soglia) VALUES ($a, $e, $s) " +
            "ON CONFLICT (AtletaId, EsercizioId) DO UPDATE SET Soglia = excluded.Soglia",
            ("$a", atletaId), ("$e", esercizioId), ("$s", s));
        cmd.ExecuteNonQuery();
    }

    /// <summary>Soglia da usare (§9): atleta-esercizio, altrimenti esercizio, altrimenti quella globale.</summary>
    public double SogliaPerdita(long atletaId, Esercizio esercizio, double sogliaGlobale)
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            "SELECT Soglia FROM SogliaAtletaEsercizio WHERE AtletaId = $a AND EsercizioId = $e",
            ("$a", atletaId), ("$e", esercizio.Id));
        return cmd.ExecuteScalar() is double s ? s : esercizio.SogliaPerdita ?? sogliaGlobale;
    }

    /// <summary>Soglia personale della coppia atleta-esercizio, null se non impostata.</summary>
    public double? SogliaAtletaEsercizio(long atletaId, long esercizioId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            "SELECT Soglia FROM SogliaAtletaEsercizio WHERE AtletaId = $a AND EsercizioId = $e",
            ("$a", atletaId), ("$e", esercizioId));
        return cmd.ExecuteScalar() is double s ? s : null;
    }

    // ---- obiettivo di profondità (§13)

    /// <summary>Spostamento eccentrico da raggiungere, in mm; null se non impostato.</summary>
    public double? ObiettivoProfondita(long atletaId, long esercizioId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            "SELECT Mm FROM ObiettivoProfondita WHERE AtletaId = $a AND EsercizioId = $e", ("$a", atletaId), ("$e", esercizioId));
        return cmd.ExecuteScalar() is double mm ? mm : null;
    }

    /// <summary>Salva l'obiettivo per la coppia atleta-esercizio; null lo toglie.</summary>
    public void ImpostaObiettivoProfondita(long atletaId, long esercizioId, double? obiettivoMm)
    {
        if (obiettivoMm is { } v && !(v >= 10 && v <= 2000))
            throw new ArgumentException("Obiettivo di profondità non valido: inserire un valore tra 10 e 2000 mm, o lasciarlo vuoto.");
        using var c = Apri();
        using var cmd = obiettivoMm is { } mm
            ? Comando(c, null,
                "INSERT INTO ObiettivoProfondita (AtletaId, EsercizioId, Mm) VALUES ($a, $e, $mm) " +
                "ON CONFLICT (AtletaId, EsercizioId) DO UPDATE SET Mm = excluded.Mm",
                ("$a", atletaId), ("$e", esercizioId), ("$mm", mm))
            : Comando(c, null, "DELETE FROM ObiettivoProfondita WHERE AtletaId = $a AND EsercizioId = $e",
                ("$a", atletaId), ("$e", esercizioId));
        cmd.ExecuteNonQuery();
    }

    /// <summary>Dopo questo tempo senza serie dell'atleta comincia una nuova seduta: le pause tra le serie sono più corte.</summary>
    public static readonly TimeSpan PausaTraSedute = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Profondità della prima ripetizione valida dell'esercizio nella seduta in corso (negli esercizi che iniziano in salita, la
    /// strada della salita); null se non ce ne sono. La seduta sono le serie dell'atleta, di qualunque esercizio, senza pause
    /// più lunghe di PausaTraSedute: non la sessione, che cambia con la massa, la zona o riavviando il programma. Le serie
    /// importate non contano.
    /// </summary>
    public double? PrimaProfonditaDellaSeduta(long atletaId, Esercizio esercizio, DateTime adesso)
    {
        using var c = Apri();
        var seduta = new List<long>();
        // le serie salvate prima della 1.0.36 non hanno l'ora: vale quella della sessione
        using (var cmd = Comando(c, null, """
            SELECT s.Id, COALESCE(s.RegistrataIl, se.DataOra) AS Ora FROM Serie s JOIN Sessione se ON se.Id = s.SessioneId
            WHERE se.AtletaId = $a AND s.Origine = $o AND Ora <= $adesso ORDER BY Ora DESC, se.Id DESC, s.Ordine DESC
            """, ("$a", atletaId), ("$o", (int)OrigineSerie.Acquisita),
            ("$adesso", adesso.ToString(FormatoDataOra, CultureInfo.InvariantCulture))))
        using (var r = cmd.ExecuteReader())
        {
            var dopo = adesso;
            while (r.Read() && LeggiDataOra(r.GetString(1)) is var ora && dopo - ora <= PausaTraSedute)
            {
                seduta.Add(r.GetInt64(0));
                dopo = ora;
            }
        }
        string colonna = esercizio.IniziaConEccentrica ? "EccDaInizialeMm" : "ConAmpiezzaMm";
        seduta.Reverse();
        foreach (long serie in seduta)
        {
            using var cmd = Comando(c, null, $"""
                SELECT r.{colonna} FROM Ripetizione r JOIN Serie s ON s.Id = r.SerieId
                WHERE s.Id = $s AND s.EsercizioId = $e AND r.Esclusa = 0 AND r.{colonna} IS NOT NULL ORDER BY r.Numero LIMIT 1
                """, ("$s", serie), ("$e", esercizio.Id));
            if (cmd.ExecuteScalar() is double mm) return mm;
        }
        return null;
    }

    // ---- soglie di rilevamento (§7)

    private const string ChiaveDurata = "Rilevamento.DurataMinimaS";
    private const string ChiaveVelocita = "Rilevamento.SogliaVelocitaMs";
    private const string ChiaveFermo = "Rilevamento.FermoFineFaseS";

    public ImpostazioniRilevamento LeggiRilevamento()
    {
        var p = new ImpostazioniRilevamento();
        return new ImpostazioniRilevamento(
            LeggiNumero(ChiaveDurata, 0.05, 2) ?? p.DurataMinimaS,
            LeggiNumero(ChiaveVelocita, 0.01, 0.5) ?? p.SogliaVelocitaMs,
            LeggiNumero(ChiaveFermo, 0.02, 1) ?? p.FermoFineFaseS);
    }

    public void SalvaRilevamento(ImpostazioniRilevamento r)
    {
        if (!(r.DurataMinimaS >= 0.05 && r.DurataMinimaS <= 2))
            throw new ArgumentException("Durata minima di una fase non valida: inserire un valore tra 0,05 e 2 s.");
        if (!(r.SogliaVelocitaMs >= 0.01 && r.SogliaVelocitaMs <= 0.5))
            throw new ArgumentException("Soglia di velocità non valida: inserire un valore tra 0,01 e 0,5 m/s.");
        if (!(r.FermoFineFaseS >= 0.02 && r.FermoFineFaseS <= 1))
            throw new ArgumentException("Fermo per fine fase non valido: inserire un valore tra 0,02 e 1 s.");
        ScriviImpostazione(ChiaveDurata, r.DurataMinimaS.ToString("R", CultureInfo.InvariantCulture));
        ScriviImpostazione(ChiaveVelocita, r.SogliaVelocitaMs.ToString("R", CultureInfo.InvariantCulture));
        ScriviImpostazione(ChiaveFermo, r.FermoFineFaseS.ToString("R", CultureInfo.InvariantCulture));
    }

    private double? LeggiNumero(string chiave, double min, double max) =>
        double.TryParse(LeggiImpostazione(chiave), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
        && v >= min && v <= max ? v : null;

    // ---- impostazioni

    public string? LeggiImpostazione(string chiave)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, "SELECT Valore FROM Impostazioni WHERE Chiave = $k", ("$k", chiave));
        return cmd.ExecuteScalar() as string;
    }

    public void ScriviImpostazione(string chiave, string valore)
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            "INSERT INTO Impostazioni (Chiave, Valore) VALUES ($k, $v) ON CONFLICT (Chiave) DO UPDATE SET Valore = excluded.Valore",
            ("$k", chiave), ("$v", valore));
        cmd.ExecuteNonQuery();
    }

    public void CancellaImpostazione(string chiave)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, "DELETE FROM Impostazioni WHERE Chiave = $k", ("$k", chiave));
        cmd.ExecuteNonQuery();
    }

    /// <summary>Preferenze salvate; un valore mancante o non valido vale come il predefinito.</summary>
    public Preferenze LeggiPreferenze()
    {
        var p = new Preferenze();
        if (Enum.TryParse<MetricaPrincipale>(LeggiImpostazione(ChiaveMetrica), out var m) && Enum.IsDefined(m)
            && !int.TryParse(LeggiImpostazione(ChiaveMetrica), out _))
            p = p with { Metrica = m };
        if (double.TryParse(LeggiImpostazione(ChiaveSoglia), NumberStyles.Float, CultureInfo.InvariantCulture, out var s)
            && s > 0 && s < 1)
            p = p with { SogliaPerdita = s };
        if (bool.TryParse(LeggiImpostazione(ChiaveSegnale), out var b)) p = p with { SegnaleAcustico = b };
        if (LeggiImpostazione(ChiaveSimulatore) is { Length: > 0 } file) p = p with { SimulatoreFile = file };
        if (double.TryParse(LeggiImpostazione(ChiaveR2), NumberStyles.Float, CultureInfo.InvariantCulture, out var r2)
            && r2 >= 0.5 && r2 <= 0.99)
            p = p with { R2Minimo = r2 };
        if (double.TryParse(LeggiImpostazione(ChiaveProfondita), NumberStyles.Float, CultureInfo.InvariantCulture, out var mm)
            && mm >= 5 && mm <= 200)
            p = p with { ToleranzaProfonditaMm = mm };
        return p;
    }

    public void SalvaPreferenze(Preferenze p)
    {
        ValidaSoglia(p.SogliaPerdita);
        if (!(p.R2Minimo >= 0.5 && p.R2Minimo <= 0.99))
            throw new ArgumentException("R² minimo dei profili non valido: inserire un valore tra 0,50 e 0,99.");
        if (!(p.ToleranzaProfonditaMm >= 5 && p.ToleranzaProfonditaMm <= 200))
            throw new ArgumentException("Tolleranza di profondità non valida: inserire un valore tra 5 e 200 mm.");
        ScriviImpostazione(ChiaveMetrica, p.Metrica.ToString());
        ScriviImpostazione(ChiaveSoglia, p.SogliaPerdita.ToString("R", CultureInfo.InvariantCulture));
        ScriviImpostazione(ChiaveSegnale, p.SegnaleAcustico.ToString());
        if (string.IsNullOrWhiteSpace(p.SimulatoreFile)) CancellaImpostazione(ChiaveSimulatore);
        else ScriviImpostazione(ChiaveSimulatore, p.SimulatoreFile.Trim());
        ScriviImpostazione(ChiaveR2, p.R2Minimo.ToString("R", CultureInfo.InvariantCulture));
        ScriviImpostazione(ChiaveProfondita, p.ToleranzaProfonditaMm.ToString("R", CultureInfo.InvariantCulture));
    }

    private static void ValidaSoglia(double soglia)
    {
        if (!(soglia >= 0.01 && soglia <= 0.99))
            throw new ArgumentException("Soglia di perdita non valida: inserire un valore tra 1% e 99%.");
    }

    // ---- supporto

    internal SqliteConnection Apri()
    {
        var c = new SqliteConnection(_stringaConnessione);
        c.Open();
        return c;
    }

    internal static SqliteCommand Comando(SqliteConnection c, SqliteTransaction? t, string sql,
        params (string Nome, object? Valore)[] parametri)
    {
        var cmd = c.CreateCommand();
        cmd.Transaction = t;
        cmd.CommandText = sql;
        foreach (var (nome, valore) in parametri) cmd.Parameters.AddWithValue(nome, valore ?? DBNull.Value);
        return cmd;
    }

    internal static void InserisciMassa(SqliteConnection c, SqliteTransaction? t, long atletaId, DateTime data, double kg)
    {
        using var cmd = Comando(c, t, "INSERT INTO MassaCorporea (AtletaId, Data, Kg) VALUES ($a, $d, $kg)",
            ("$a", atletaId), ("$d", data.ToString(FormatoDataOra, CultureInfo.InvariantCulture)), ("$kg", kg));
        cmd.ExecuteNonQuery();
    }

    private static string? Vuoto(string? testo) => string.IsNullOrWhiteSpace(testo) ? null : testo.Trim();

    private static string? Testo(SqliteDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);
}
