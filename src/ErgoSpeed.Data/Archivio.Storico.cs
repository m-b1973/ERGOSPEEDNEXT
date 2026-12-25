using System.Globalization;
using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Data;

public sealed partial class Archivio
{
    public void AggiornaAtleta(Atleta a)
    {
        if (string.IsNullOrWhiteSpace(a.Nome)) throw new ArgumentException("Il nome dell'atleta è obbligatorio.");
        using var c = Apri();
        using var cmd = Comando(c, null,
            "UPDATE Atleta SET Nome = $n, Cognome = $c, Squadra = $s, DataNascita = $d, Note = $note WHERE Id = $id",
            ("$n", a.Nome.Trim()), ("$c", (a.Cognome ?? "").Trim()), ("$s", Vuoto(a.Squadra)),
            ("$d", a.DataNascita?.ToString(FormatoData, CultureInfo.InvariantCulture)), ("$note", Vuoto(a.Note)),
            ("$id", a.Id));
        cmd.ExecuteNonQuery();
    }

    /// <summary>Elimina l'atleta con massa corporea, soglie, sessioni, serie e ripetizioni (ON DELETE CASCADE).</summary>
    public void EliminaAtleta(long atletaId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, "DELETE FROM Atleta WHERE Id = $id", ("$id", atletaId));
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<string> Squadre()
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            "SELECT DISTINCT Squadra FROM Atleta WHERE Squadra IS NOT NULL AND Squadra <> '' ORDER BY Squadra COLLATE NOCASE");
        using var r = cmd.ExecuteReader();
        var elenco = new List<string>();
        while (r.Read()) elenco.Add(r.GetString(0));
        return elenco;
    }

    public IReadOnlyList<MisuraMassa> StoricoMassa(long atletaId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            "SELECT Data, Kg FROM MassaCorporea WHERE AtletaId = $a ORDER BY Data DESC, Id DESC", ("$a", atletaId));
        using var r = cmd.ExecuteReader();
        var elenco = new List<MisuraMassa>();
        while (r.Read()) elenco.Add(new MisuraMassa(LeggiDataOra(r.GetString(0)), r.GetDouble(1)));
        return elenco;
    }

    /// <summary>Sessioni dalla più recente; limite null = tutte.</summary>
    public IReadOnlyList<RiepilogoSessione> Sessioni(FiltroSessioni f, int? limite = null)
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            """
            SELECT se.Id, se.AtletaId, TRIM(a.Nome || ' ' || a.Cognome), se.DataOra, se.MassaCorporeaKg, se.Tipo, se.Note,
                   (SELECT COUNT(*) FROM Serie s WHERE s.SessioneId = se.Id),
                   (SELECT GROUP_CONCAT(Nome, ', ') FROM
                       (SELECT DISTINCT e.Nome FROM Serie s JOIN Esercizio e ON e.Id = s.EsercizioId
                        WHERE s.SessioneId = se.Id ORDER BY e.Nome COLLATE NOCASE)),
                   EXISTS (SELECT 1 FROM Serie s WHERE s.SessioneId = se.Id AND s.Origine <> 0), se.ZonaMinPercento, se.ZonaMaxPercento
            FROM Sessione se JOIN Atleta a ON a.Id = se.AtletaId
            WHERE ($a IS NULL OR se.AtletaId = $a) AND ($id IS NULL OR se.Id = $id)
              AND ($e IS NULL OR EXISTS (SELECT 1 FROM Serie s WHERE s.SessioneId = se.Id AND s.EsercizioId = $e))
              AND ($da IS NULL OR se.DataOra >= $da)
              AND ($fino IS NULL OR se.DataOra < $fino)
            ORDER BY se.DataOra DESC, se.Id DESC
            LIMIT $limite
            """,
            ("$a", f.AtletaId), ("$e", f.EsercizioId),
            ("$da", f.Da?.Date.ToString(FormatoDataOra, CultureInfo.InvariantCulture)),
            ("$fino", f.A?.Date.AddDays(1).ToString(FormatoDataOra, CultureInfo.InvariantCulture)),
            ("$limite", limite ?? -1), ("$id", f.SessioneId));
        using var r = cmd.ExecuteReader();
        var elenco = new List<RiepilogoSessione>();
        while (r.Read())
        {
            elenco.Add(new RiepilogoSessione(r.GetInt64(0), r.GetInt64(1), r.GetString(2), LeggiDataOra(r.GetString(3)),
                r.GetDouble(4), (TipoSessione)r.GetInt32(5), Testo(r, 6), r.GetInt32(7), Testo(r, 8) ?? "",
                r.GetInt64(9) != 0, r.IsDBNull(10) ? null : r.GetDouble(10), r.IsDBNull(11) ? null : r.GetDouble(11)));
        }
        return elenco;
    }

    public RiepilogoSessione LeggiSessione(long sessioneId) =>
        Sessioni(new FiltroSessioni(SessioneId: sessioneId)).SingleOrDefault()
        ?? throw new KeyNotFoundException($"Sessione {sessioneId} non trovata.");

    public IReadOnlyList<RiepilogoSerie> SerieDellaSessione(long sessioneId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            """
            SELECT s.Id, s.Ordine, s.EsercizioId, e.Nome, s.CaricoKg, s.Stato, s.Origine, s.Metrica,
                   (SELECT COUNT(*) FROM Ripetizione r WHERE r.SerieId = s.Id AND r.Esclusa = 0),
                   (SELECT MAX(CASE WHEN s.Metrica = 0 THEN r.MpvMs ELSE r.ConVelocitaMediaMs END)
                    FROM Ripetizione r WHERE r.SerieId = s.Id AND r.Esclusa = 0),
                   s.Correzioni, s.DivisaDa,
                   (SELECT COUNT(*) FROM VideoSerie v WHERE v.SerieId = s.Id)
            FROM Serie s JOIN Esercizio e ON e.Id = s.EsercizioId
            WHERE s.SessioneId = $s ORDER BY s.Ordine
            """,
            ("$s", sessioneId));
        using var r = cmd.ExecuteReader();
        var elenco = new List<RiepilogoSerie>();
        while (r.Read())
        {
            elenco.Add(new RiepilogoSerie(r.GetInt64(0), r.GetInt32(1), r.GetInt64(2), r.GetString(3), r.GetDouble(4),
                (StatoSerie)r.GetInt32(5), (OrigineSerie)r.GetInt32(6), (MetricaPrincipale)r.GetInt32(7), r.GetInt32(8),
                r.IsDBNull(9) ? null : r.GetDouble(9), r.IsDBNull(10) ? null : r.GetString(10),
                r.IsDBNull(11) ? null : r.GetInt64(11), r.GetInt32(12)));
        }
        return elenco;
    }

    public void AggiornaNoteSessione(long sessioneId, string? note)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, "UPDATE Sessione SET Note = $n WHERE Id = $id", ("$n", Vuoto(note)), ("$id", sessioneId));
        cmd.ExecuteNonQuery();
    }

    /// <summary>Elimina la sessione con serie, campioni e ripetizioni (ON DELETE CASCADE). La massa registrata resta.</summary>
    public void EliminaSessione(long sessioneId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, "DELETE FROM Sessione WHERE Id = $id", ("$id", sessioneId));
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// Elimina la sessione (serie, ripetizioni, campioni) e i profili creati da lei, in una sola transazione: serve
    /// quando la registrazione non è attendibile e quindi non lo è nemmeno il profilo che ne deriva.
    /// </summary>
    public void EliminaSessioneEProfili(long sessioneId)
    {
        using var c = Apri();
        using var t = c.BeginTransaction();
        using (var p = Comando(c, t, "DELETE FROM ProfiloCaricoVelocita WHERE SessioneId = $id", ("$id", sessioneId)))
            p.ExecuteNonQuery();
        using (var s = Comando(c, t, "DELETE FROM Sessione WHERE Id = $id", ("$id", sessioneId)))
            s.ExecuteNonQuery();
        t.Commit();
    }

    /// <summary>
    /// True se una serie è già stata importata da questo file: stesso percorso completo (maiuscole ignorate) oppure
    /// stessa impronta del contenuto, cioè lo stesso file copiato altrove.
    /// </summary>
    public bool GiaImportato(string percorsoCompleto, string? impronta = null)
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            "SELECT EXISTS (SELECT 1 FROM Serie WHERE FileOrigine = $f COLLATE NOCASE) " +
            "OR ($h IS NOT NULL AND EXISTS (SELECT 1 FROM Serie WHERE ImprontaOrigine = $h))",
            ("$f", percorsoCompleto), ("$h", impronta));
        return (long)cmd.ExecuteScalar()! != 0;
    }

    public bool EsisteSessione(long sessioneId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, "SELECT EXISTS (SELECT 1 FROM Sessione WHERE Id = $id)", ("$id", sessioneId));
        return (long)cmd.ExecuteScalar()! != 0;
    }

    private static DateTime LeggiDataOra(string testo) =>
        DateTime.ParseExact(testo, FormatoDataOra, CultureInfo.InvariantCulture);
}
