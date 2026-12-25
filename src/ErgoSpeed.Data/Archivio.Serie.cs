using System.Globalization;
using ErgoSpeed.Analysis.Ripetizioni;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.Data;

public sealed partial class Archivio
{
    private const string ColonneRipetizione =
        "Numero, Esclusa, Perdita, " +
        "ConInizioS, ConAmpiezzaMm, ConDurataS, ConVelocitaMediaMs, ConVelocitaPiccoMs, ConTempoAlPiccoS, ConPosizionePiccoMm, " +
        "EccInizioS, EccAmpiezzaMm, EccDurataS, EccVelocitaMediaMs, EccVelocitaPiccoMs, EccTempoAlPiccoS, EccPosizionePiccoMm, " +
        "PropDurataS, PropPercentuale, MpvMs, ForzaMediaN, PotenzaMediaW, PotenzaPiccoW";

    /// <summary>Le 30 colonne delle misure da accelerazione (migrazione 5), salita poi discesa, nell'ordine di MisureDinamiche.</summary>
    private static readonly string ColonneDinamica = string.Join(", ",
        new[] { "Con", "Ecc" }.SelectMany(f => MisureDinamiche.Nomi.Select(n => f + n)));

    private const string ColonneDaIniziale = "DinamicaCalcolata, EccDaInizialeMm, ConOltreInizialeMm, ConAnticipoInversioneS";

    /// <summary>Nuova sessione; la massa corporea viene registrata anche nello storico dell'atleta (§11).</summary>
    public long CreaSessione(long atletaId, DateTime dataOra, double massaCorporeaKg,
        TipoSessione tipo = TipoSessione.Allenamento, string? note = null, double? zonaMinPercento = null,
        double? zonaMaxPercento = null)
    {
        ValidaMassa(massaCorporeaKg);
        if (zonaMinPercento is not null || zonaMaxPercento is not null)
        {
            if (zonaMinPercento is not { } zMin || zonaMaxPercento is not { } zMax)
                throw new ArgumentException("Zona obiettivo incompleta: indicare sia il minimo sia il massimo.");
            ValidaZona(zMin, zMax);
        }
        using var c = Apri();
        using var t = c.BeginTransaction();
        using var cmd = Comando(c, t,
            "INSERT INTO Sessione (AtletaId, DataOra, MassaCorporeaKg, Tipo, Note, ZonaMinPercento, ZonaMaxPercento) " +
            "VALUES ($a, $d, $m, $t, $n, $zmin, $zmax) RETURNING Id",
            ("$a", atletaId), ("$d", dataOra.ToString(FormatoDataOra, CultureInfo.InvariantCulture)),
            ("$m", massaCorporeaKg), ("$t", (int)tipo), ("$n", Vuoto(note)), ("$zmin", zonaMinPercento),
            ("$zmax", zonaMaxPercento));
        long id = (long)cmd.ExecuteScalar()!;
        InserisciMassa(c, t, atletaId, dataOra, massaCorporeaKg);
        t.Commit();
        return id;
    }

    /// <summary>Salva serie, campioni e ripetizioni in un'unica transazione (§12): o tutto o niente.</summary>
    public long SalvaSerie(SerieDaSalvare s)
    {
        using var c = Apri();
        using var t = c.BeginTransaction();

        using var ordine = Comando(c, t, "SELECT COALESCE(MAX(Ordine), 0) + 1 FROM Serie WHERE SessioneId = $s",
            ("$s", s.SessioneId));
        long prossimo = (long)ordine.ExecuteScalar()!;

        using var serie = Comando(c, t,
            "INSERT INTO Serie (SessioneId, EsercizioId, CaricoKg, Ordine, Stato, Riferimento, SogliaUsata, Metrica, " +
            "Origine, FileOrigine, ImprontaOrigine, RegistrataIl, ProfiloId) VALUES ($s, $e, $c, $o, $st, $r, $so, $m, $or, $f, $h, $q, " +
            "(SELECT Id FROM ProfiloCaricoVelocita WHERE Id = $p)) RETURNING Id",
            ("$s", s.SessioneId), ("$e", s.EsercizioId), ("$c", s.CaricoKg), ("$o", prossimo), ("$st", (int)s.Stato),
            ("$r", s.Riferimento), ("$so", s.SogliaUsata), ("$m", (int)s.Metrica), ("$or", (int)s.Origine),
            ("$f", s.FileOrigine), ("$h", s.ImprontaOrigine), ("$p", s.ProfiloId),
            ("$q", s.RegistrataIl?.ToString(FormatoDataOra, CultureInfo.InvariantCulture)));
        long id = (long)serie.ExecuteScalar()!;

        using var campioni = Comando(c, t,
            "INSERT INTO CampioniSerie (SerieId, Dati, VersioneFormato) VALUES ($id, $d, $v)",
            ("$id", id), ("$d", CodificaCampioni.Comprimi(s.Campioni)), ("$v", CodificaCampioni.Versione));
        campioni.ExecuteNonQuery();

        InserisciRipetizioni(c, t, id, s.Ripetizioni);

        t.Commit();
        return id;
    }

    private static void InserisciRipetizioni(SqliteConnection c, SqliteTransaction t, long id,
        IReadOnlyList<RipetizioneArchiviata> ripetizioni)
    {
        string segnaposti = string.Join(", ", Enumerable.Range(0, 57).Select(i => "$p" + i));
        foreach (var r in ripetizioni)
        {
            var m = r.Misure;
            var ecc = m.Eccentrica;
            object?[] valori =
            [
                m.Numero, r.Esclusa, r.Perdita,
                m.Concentrica.InizioS, m.Concentrica.AmpiezzaMm, m.Concentrica.DurataS, m.Concentrica.VelocitaMediaMs,
                m.Concentrica.VelocitaPiccoMs, m.Concentrica.TempoAlPiccoS, m.Concentrica.PosizionePiccoMm,
                ecc?.InizioS, ecc?.AmpiezzaMm, ecc?.DurataS, ecc?.VelocitaMediaMs, ecc?.VelocitaPiccoMs,
                ecc?.TempoAlPiccoS, ecc?.PosizionePiccoMm,
                m.Propulsiva.DurataPropulsivaS, m.Propulsiva.PercentualePropulsiva, m.Propulsiva.MpvMs,
                m.Propulsiva.ForzaMediaN, m.Propulsiva.PotenzaMediaW, m.Propulsiva.PotenzaPiccoW,
                .. Dinamica(m.DinamicaConcentrica), .. Dinamica(m.DinamicaEccentrica),
                m.DinamicaConcentrica is null ? 0 : 1, m.EccentricoDaInizialeMm, m.ConcentricoOltreInizialeMm,
                m.AnticipoInversioneS,
            ];
            using var rip = Comando(c, t,
                $"INSERT INTO Ripetizione (SerieId, {ColonneRipetizione}, {ColonneDinamica}, {ColonneDaIniziale}) VALUES ($id, {segnaposti})",
                [("$id", id), .. valori.Select((v, i) => ("$p" + i, Finito(v)))]);
            rip.ExecuteNonQuery();
        }
    }

    public SerieSalvata LeggiSerie(long id) => LeggiSerie(id, conCampioni: true);

    /// <summary>La serie con le ripetizioni; senza conCampioni non decomprime i campioni grezzi (Campioni vuoto).</summary>
    public SerieSalvata LeggiSerie(long id, bool conCampioni)
    {
        string colonneCampioni = conCampioni ? "k.Dati, k.VersioneFormato" : "NULL, 0";
        string join = conCampioni ? "LEFT JOIN CampioniSerie k ON k.SerieId = s.Id " : "";
        using var c = Apri();
        using var cmd = Comando(c, null,
            "SELECT s.SessioneId, s.EsercizioId, s.CaricoKg, s.Ordine, s.Stato, s.Riferimento, s.SogliaUsata, s.Metrica, " +
            $"{colonneCampioni}, s.Origine, s.FileOrigine, s.ProfiloId, s.Correzioni, s.DivisaDa " +
            $"FROM Serie s {join}WHERE s.Id = $id",
            ("$id", id));
        using var r = cmd.ExecuteReader();
        if (!r.Read()) throw new KeyNotFoundException($"Serie {id} non trovata.");
        IReadOnlyList<Analysis.Campione> campioni =
            r.IsDBNull(8) ? [] : CodificaCampioni.Decomprimi((byte[])r.GetValue(8), r.GetInt32(9));
        return new SerieSalvata(id, r.GetInt64(0), r.GetInt64(1), r.GetDouble(2), r.GetInt32(3), (StatoSerie)r.GetInt32(4),
            r.GetString(5), r.GetDouble(6), (MetricaPrincipale)r.GetInt32(7), campioni, LeggiRipetizioni(c, id),
            (OrigineSerie)r.GetInt32(10), r.IsDBNull(11) ? null : r.GetString(11), r.IsDBNull(12) ? null : r.GetInt64(12),
            r.IsDBNull(13) ? null : r.GetString(13), r.IsDBNull(14) ? null : r.GetInt64(14));
    }

    public int NumeroSerie(long sessioneId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, "SELECT COUNT(*) FROM Serie WHERE SessioneId = $s", ("$s", sessioneId));
        return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static List<RipetizioneArchiviata> LeggiRipetizioni(SqliteConnection c, long serieId)
    {
        using var cmd = Comando(c, null, $"SELECT {ColonneRipetizione}, {ColonneDinamica}, {ColonneDaIniziale} FROM Ripetizione WHERE SerieId = $id ORDER BY Numero",
            ("$id", serieId));
        using var r = cmd.ExecuteReader();
        var elenco = new List<RipetizioneArchiviata>();
        while (r.Read())
        {
            var concentrica = new MisureFase(VersoFase.Concentrica, D(r, 3), D(r, 4), D(r, 5), D(r, 6), D(r, 7), D(r, 8), D(r, 9));
            MisureFase? eccentrica = r.IsDBNull(10) ? null
                : new MisureFase(VersoFase.Eccentrica, D(r, 10), D(r, 11), D(r, 12), D(r, 13), D(r, 14), D(r, 15), D(r, 16));
            var propulsiva = new MisurePropulsive(D(r, 17), D(r, 18), D(r, 19), D(r, 20), D(r, 21), D(r, 22));
            // Una fase è calcolata se la ripetizione è segnata e il suo lavoro non è NULL: le serie senza campioni vengono
            // segnate con tutte le colonne NULL e devono restare senza misure.
            bool segnata = r.GetInt64(53) != 0;
            MisureDinamiche? LeggiDinamica(int da) =>
                segnata && !r.IsDBNull(da + IndiceLavoro)
                    ? MisureDinamiche.DaOrdine(Enumerable.Range(da, 15).Select(i => D(r, i)).ToList())
                    : null;
            var ripetizione = new Ripetizione(r.GetInt32(0), concentrica, propulsiva, eccentrica)
            {
                DinamicaConcentrica = LeggiDinamica(23),
                DinamicaEccentrica = eccentrica is null ? null : LeggiDinamica(38),
                EccentricoDaInizialeMm = D(r, 54),
                ConcentricoOltreInizialeMm = D(r, 55),
                AnticipoInversioneS = r.IsDBNull(56) ? 0 : r.GetDouble(56),
            };
            elenco.Add(new RipetizioneArchiviata(ripetizione, r.GetInt64(1) != 0, r.IsDBNull(2) ? null : r.GetDouble(2)));
        }
        return elenco;
    }

    private static readonly int IndiceLavoro = MisureDinamiche.Nomi.ToList().IndexOf(nameof(MisureDinamiche.LavoroJ));

    /// <summary>I 15 valori di una fase da salvare (tutti NULL se la fase non ha misure da accelerazione).</summary>
    private static object?[] Dinamica(MisureDinamiche? d) => d is null ? new object?[15] : d.InOrdine().Cast<object?>().ToArray();

    /// <summary>I valori non finiti diventano NULL e si rileggono come NaN.</summary>
    private static object? Finito(object? valore) => valore is double d && !double.IsFinite(d) ? null : valore;

    private static double D(SqliteDataReader r, int i) => r.IsDBNull(i) ? double.NaN : r.GetDouble(i);
}
