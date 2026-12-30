using System.Globalization;
using System.Text.Json;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.Data;

public sealed partial class Archivio
{
    private const string SelezioneProfili =
        "SELECT p.Id, p.AtletaId, p.EsercizioId, p.Data, p.SessioneId, p.Metrica, p.A, p.B, p.R2, p.MvtMs, p.UnoRmKg, " +
        "p.CaricoMinKg, p.CaricoMaxKg, p.Punti, f.F0N, f.V0Ms, f.PmaxW, f.Sfv, f.R2, f.MassaCorporeaKg, " +
        "f.CaricoOttimaleKg, f.Punti, p.ProfonditaMinMm, p.ProfonditaMaxMm " +
        "FROM ProfiloCaricoVelocita p LEFT JOIN ProfiloForzaVelocita f ON f.ProfiloCaricoVelocitaId = p.Id ";

    /// <summary>Salva i due profili in una sola transazione; restituisce l'Id del profilo carico-velocità.</summary>
    public long SalvaProfilo(long atletaId, long esercizioId, DateTime data, long? sessioneId,
        ProfiloCaricoVelocita caricoVelocita, ProfiloForzaVelocita? forzaVelocita, IntervalloProfondita? profondita = null)
    {
        using var c = Apri();
        using var t = c.BeginTransaction();
        using var cv = Comando(c, t,
            "INSERT INTO ProfiloCaricoVelocita (AtletaId, EsercizioId, Data, SessioneId, Metrica, A, B, R2, MvtMs, UnoRmKg, " +
            "CaricoMinKg, CaricoMaxKg, Punti, ProfonditaMinMm, ProfonditaMaxMm) " +
            "VALUES ($a, $e, $d, $s, $m, $pa, $pb, $r2, $mvt, $rm, $min, $max, $punti, $pmin, $pmax) " +
            "RETURNING Id",
            ("$a", atletaId), ("$e", esercizioId), ("$d", data.ToString(FormatoDataOra, CultureInfo.InvariantCulture)),
            ("$s", sessioneId), ("$m", (int)caricoVelocita.Metrica), ("$pa", caricoVelocita.A), ("$pb", caricoVelocita.B),
            ("$r2", caricoVelocita.R2), ("$mvt", caricoVelocita.MvtMs), ("$rm", caricoVelocita.UnoRmKg),
            ("$min", caricoVelocita.CaricoMinKg), ("$max", caricoVelocita.CaricoMaxKg),
            ("$punti", JsonSerializer.Serialize(caricoVelocita.Punti)), ("$pmin", profondita?.MinMm),
            ("$pmax", profondita?.MaxMm));
        long id = (long)cv.ExecuteScalar()!;
        if (forzaVelocita is { } fv) InserisciForzaVelocita(c, t, id, fv);
        t.Commit();
        return id;
    }

    private static void InserisciForzaVelocita(SqliteConnection c, SqliteTransaction t, long id, ProfiloForzaVelocita fv)
    {
        using var f = Comando(c, t,
            "INSERT INTO ProfiloForzaVelocita (ProfiloCaricoVelocitaId, F0N, V0Ms, PmaxW, Sfv, R2, MassaCorporeaKg, " +
            "CaricoOttimaleKg, Punti) VALUES ($p, $f0, $v0, $pmax, $sfv, $r2, $mc, $ott, $punti)",
            ("$p", id), ("$f0", fv.F0N), ("$v0", fv.V0Ms), ("$pmax", fv.PmaxW), ("$sfv", fv.Sfv), ("$r2", fv.R2),
            ("$mc", fv.MassaCorporeaKg),
            ("$ott", double.IsFinite(fv.CaricoOttimaleKg) ? fv.CaricoOttimaleKg : (double?)null),
            ("$punti", JsonSerializer.Serialize(fv.Punti)));
        f.ExecuteNonQuery();
    }

    /// <summary>Riscrive sul posto i due profili (stesso Id: le serie che lo usano come riferimento restano collegate).</summary>
    private static void RiscriviProfilo(SqliteConnection c, SqliteTransaction t, long id, ProfiloCaricoVelocita cv,
        ProfiloForzaVelocita? fv)
    {
        using (var u = Comando(c, t,
                   "UPDATE ProfiloCaricoVelocita SET Metrica = $m, A = $pa, B = $pb, R2 = $r2, MvtMs = $mvt, UnoRmKg = $rm, " +
                   "CaricoMinKg = $min, CaricoMaxKg = $max, Punti = $punti WHERE Id = $id",
                   ("$id", id), ("$m", (int)cv.Metrica), ("$pa", cv.A), ("$pb", cv.B), ("$r2", cv.R2), ("$mvt", cv.MvtMs),
                   ("$rm", cv.UnoRmKg), ("$min", cv.CaricoMinKg), ("$max", cv.CaricoMaxKg),
                   ("$punti", JsonSerializer.Serialize(cv.Punti))))
            u.ExecuteNonQuery();
        using (var d = Comando(c, t, "DELETE FROM ProfiloForzaVelocita WHERE ProfiloCaricoVelocitaId = $id", ("$id", id)))
            d.ExecuteNonQuery();
        if (fv is not null) InserisciForzaVelocita(c, t, id, fv);
    }

    /// <summary>Profili dell'atleta per l'esercizio, dal più recente.</summary>
    public IReadOnlyList<ProfiloSalvato> Profili(long atletaId, long esercizioId) =>
        LeggiProfili("WHERE p.AtletaId = $a AND p.EsercizioId = $e ORDER BY p.Data DESC, p.Id DESC",
            ("$a", atletaId), ("$e", esercizioId));

    /// <summary>Profili creati da una sessione (uno per esercizio di solito), in ordine di creazione.</summary>
    public IReadOnlyList<ProfiloSalvato> ProfiliDellaSessione(long sessioneId) =>
        LeggiProfili("WHERE p.SessioneId = $s ORDER BY p.Id", ("$s", sessioneId));

    public ProfiloSalvato? LeggiProfilo(long id) =>
        LeggiProfili("WHERE p.Id = $id", ("$id", id)).SingleOrDefault();

    public ProfiloSalvato? UltimoProfilo(long atletaId, long esercizioId) =>
        LeggiProfili("WHERE p.AtletaId = $a AND p.EsercizioId = $e ORDER BY p.Data DESC, p.Id DESC LIMIT 1",
            ("$a", atletaId), ("$e", esercizioId)).SingleOrDefault();

    /// <summary>L'ultimo profilo dell'atleta per ogni esercizio (confronto tra esercizi, scheda atleta).</summary>
    public IReadOnlyList<ProfiloSalvato> UltimiProfili(long atletaId) =>
        LeggiProfili(
            "WHERE p.AtletaId = $a AND p.Id = (SELECT q.Id FROM ProfiloCaricoVelocita q WHERE q.AtletaId = p.AtletaId " +
            "AND q.EsercizioId = p.EsercizioId ORDER BY q.Data DESC, q.Id DESC LIMIT 1) ORDER BY (SELECT Nome FROM Esercizio WHERE Id = p.EsercizioId) COLLATE NOCASE",
            ("$a", atletaId));

    /// <summary>Elimina il profilo e il suo forza-velocità; le serie che lo usavano restano con ProfiloId null.</summary>
    public void EliminaProfilo(long profiloId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, "DELETE FROM ProfiloCaricoVelocita WHERE Id = $id", ("$id", profiloId));
        cmd.ExecuteNonQuery();
    }

    /// <summary>Elimina più profili in una sola transazione: o tutti o nessuno.</summary>
    public void EliminaProfili(IEnumerable<long> profiliId)
    {
        using var c = Apri();
        using var t = c.BeginTransaction();
        foreach (long id in profiliId)
        {
            using var cmd = Comando(c, t, "DELETE FROM ProfiloCaricoVelocita WHERE Id = $id", ("$id", id));
            cmd.ExecuteNonQuery();
        }
        t.Commit();
    }

    /// <summary>Sessioni dell'atleta con almeno CarichiMinimi carichi distinti dell'esercizio, dalla più recente.</summary>
    public IReadOnlyList<SessionePerProfilo> SessioniPerProfilo(long atletaId, long esercizioId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            """
            SELECT se.Id, se.DataOra, se.Tipo, COUNT(DISTINCT ROUND(s.CaricoKg, 2)),
                   EXISTS (SELECT 1 FROM ProfiloCaricoVelocita p WHERE p.SessioneId = se.Id AND p.EsercizioId = $e)
            FROM Sessione se JOIN Serie s ON s.SessioneId = se.Id AND s.EsercizioId = $e
            WHERE se.AtletaId = $a
            GROUP BY se.Id
            HAVING COUNT(DISTINCT ROUND(s.CaricoKg, 2)) >= $min
            ORDER BY se.DataOra DESC, se.Id DESC
            """,
            ("$a", atletaId), ("$e", esercizioId), ("$min", CalcoloProfili.CarichiMinimi));
        using var r = cmd.ExecuteReader();
        var elenco = new List<SessionePerProfilo>();
        while (r.Read())
        {
            elenco.Add(new SessionePerProfilo(r.GetInt64(0), LeggiDataOra(r.GetString(1)), (TipoSessione)r.GetInt32(2),
                r.GetInt32(3), r.GetInt64(4) != 0));
        }
        return elenco;
    }

    private IReadOnlyList<ProfiloSalvato> LeggiProfili(string condizione, params (string, object?)[] parametri)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, SelezioneProfili + condizione, parametri);
        using var r = cmd.ExecuteReader();
        var elenco = new List<ProfiloSalvato>();
        while (r.Read()) elenco.Add(LeggiProfilo(r));
        return elenco;
    }

    private static ProfiloSalvato LeggiProfilo(SqliteDataReader r)
    {
        var cv = new ProfiloCaricoVelocita((MetricaPrincipale)r.GetInt32(5), r.GetDouble(6), r.GetDouble(7), r.GetDouble(8),
            r.GetDouble(9), r.GetDouble(10), r.GetDouble(11), r.GetDouble(12),
            JsonSerializer.Deserialize<List<PuntoCaricoVelocita>>(r.GetString(13)) ?? []);
        ProfiloForzaVelocita? fv = r.IsDBNull(14)
            ? null
            : new ProfiloForzaVelocita(r.GetDouble(14), r.GetDouble(15), r.GetDouble(16), r.GetDouble(17), r.GetDouble(18),
                r.GetDouble(19), r.IsDBNull(20) ? double.NaN : r.GetDouble(20),
                JsonSerializer.Deserialize<List<PuntoForzaVelocita>>(r.GetString(21)) ?? []);
        IntervalloProfondita? profondita = r.IsDBNull(22) || r.IsDBNull(23)
            ? null : new IntervalloProfondita(r.GetDouble(22), r.GetDouble(23));
        return new ProfiloSalvato(r.GetInt64(0), r.GetInt64(1), r.GetInt64(2), LeggiDataOra(r.GetString(3)),
            r.IsDBNull(4) ? null : r.GetInt64(4), cv, fv, profondita);
    }
}
