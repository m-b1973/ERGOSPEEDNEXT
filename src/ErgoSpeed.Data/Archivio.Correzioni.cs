using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Profili;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.Data;

/// <summary>
/// Una serie già salvata con i dati corretti e le ripetizioni ricalcolate. Campioni null = restano quelli salvati;
/// Nota = riga da aggiungere alle correzioni della serie; DivisaDa null = resta quello di prima.
/// </summary>
public sealed record SerieRiscritta(long SerieId, long EsercizioId, double CaricoKg, string Riferimento, long? ProfiloId,
    IReadOnlyList<RipetizioneArchiviata> Ripetizioni, IReadOnlyList<Campione>? Campioni = null, string? Nota = null,
    long? DivisaDa = null);

/// <summary>Nuova parte di una divisione: va subito dopo la serie in posizione DopoOrdine, le seguenti scalano.</summary>
public sealed record SerieAggiunta(SerieDaSalvare Dati, int DopoOrdine, string? Nota, long? DivisaDa);

/// <summary>Profilo della sessione ricalcolato; CaricoVelocita null = non è più calcolabile e va eliminato.</summary>
public sealed record ProfiloRiscritto(long ProfiloId, ProfiloCaricoVelocita? CaricoVelocita, ProfiloForzaVelocita? ForzaVelocita);

/// <summary>
/// Tutto quello che cambia con una correzione, una divisione o un'unione, da scrivere in una sola transazione. Si applica
/// in quest'ordine: massa, serie tolte (le seguenti salgono), serie riscritte, serie aggiunte nell'ordine dato, profili.
/// </summary>
public sealed record CorrezioneArchivio(long SessioneId, double? MassaCorporeaKg = null,
    IReadOnlyList<SerieRiscritta>? Riscritte = null, IReadOnlyList<SerieAggiunta>? Aggiunte = null,
    IReadOnlyList<long>? SerieTolte = null, IReadOnlyList<ProfiloRiscritto>? Profili = null);

public sealed partial class Archivio
{
    /// <summary>Applica la correzione: o tutto o niente.</summary>
    public void ApplicaCorrezione(CorrezioneArchivio k)
    {
        if (k.MassaCorporeaKg is { } massa) ValidaMassa(massa);
        using var c = Apri();
        using var t = c.BeginTransaction();

        if (k.MassaCorporeaKg is { } kg)
        {
            // anche la misura nello storico della massa, registrata con la data della sessione
            Esegui(c, t, "UPDATE MassaCorporea SET Kg = $kg WHERE AtletaId = (SELECT AtletaId FROM Sessione WHERE Id = $s) " +
                         "AND Data = (SELECT DataOra FROM Sessione WHERE Id = $s)", ("$kg", kg), ("$s", k.SessioneId));
            Esegui(c, t, "UPDATE Sessione SET MassaCorporeaKg = $kg WHERE Id = $s", ("$kg", kg), ("$s", k.SessioneId));
        }

        foreach (long tolta in k.SerieTolte ?? [])
        {
            using var ordine = Comando(c, t, "SELECT Ordine FROM Serie WHERE Id = $id AND SessioneId = $s",
                ("$id", tolta), ("$s", k.SessioneId));
            long posto = ordine.ExecuteScalar() as long? ?? throw new KeyNotFoundException($"Serie {tolta} non trovata.");
            // la serie sparisce perché riunita alla prima parte: i suoi video passano a quella
            if (k.Riscritte is [var prima, ..]) CopiaVideo(c, t, tolta, prima.SerieId);
            Esegui(c, t, "DELETE FROM Serie WHERE Id = $id", ("$id", tolta));
            Scala(c, t, k.SessioneId, posto, -1);
        }

        foreach (var r in k.Riscritte ?? [])
        {
            int righe = Esegui(c, t,
                "UPDATE Serie SET EsercizioId = $e, CaricoKg = $c, Riferimento = $r, " +
                "ProfiloId = (SELECT Id FROM ProfiloCaricoVelocita WHERE Id = $p), " +
                "Correzioni = COALESCE(Correzioni || char(10) || $nota, $nota, Correzioni), DivisaDa = COALESCE($dd, DivisaDa) " +
                "WHERE Id = $id AND SessioneId = $s",
                ("$e", r.EsercizioId), ("$c", r.CaricoKg), ("$r", r.Riferimento), ("$p", r.ProfiloId), ("$nota", r.Nota),
                ("$dd", r.DivisaDa), ("$id", r.SerieId), ("$s", k.SessioneId));
            if (righe == 0) throw new KeyNotFoundException($"Serie {r.SerieId} non trovata.");
            if (r.Campioni is { Count: > 0 } campioni)
                Esegui(c, t, "UPDATE CampioniSerie SET Dati = $d, VersioneFormato = $v WHERE SerieId = $id",
                    ("$d", CodificaCampioni.Comprimi(campioni)), ("$v", CodificaCampioni.Versione), ("$id", r.SerieId));
            Esegui(c, t, "DELETE FROM Ripetizione WHERE SerieId = $id", ("$id", r.SerieId));
            InserisciRipetizioni(c, t, r.SerieId, r.Ripetizioni);
        }

        foreach (var a in k.Aggiunte ?? [])
        {
            var s = a.Dati;
            Scala(c, t, k.SessioneId, a.DopoOrdine, +1);
            using var serie = Comando(c, t,
                "INSERT INTO Serie (SessioneId, EsercizioId, CaricoKg, Ordine, Stato, Riferimento, SogliaUsata, Metrica, " +
                "Origine, FileOrigine, ImprontaOrigine, ProfiloId, Correzioni, DivisaDa, RegistrataIl) VALUES ($s, $e, $c, $o, $st, $r, $so, " +
                "$m, $or, $f, $h, (SELECT Id FROM ProfiloCaricoVelocita WHERE Id = $p), $nota, $dd, " +
                "(SELECT RegistrataIl FROM Serie WHERE Id = $dd)) RETURNING Id",
                ("$s", k.SessioneId), ("$e", s.EsercizioId), ("$c", s.CaricoKg), ("$o", a.DopoOrdine + 1), ("$st", (int)s.Stato),
                ("$r", s.Riferimento), ("$so", s.SogliaUsata), ("$m", (int)s.Metrica), ("$or", (int)s.Origine),
                ("$f", s.FileOrigine), ("$h", s.ImprontaOrigine), ("$p", s.ProfiloId), ("$nota", a.Nota), ("$dd", a.DivisaDa));
            long id = (long)serie.ExecuteScalar()!;
            if (s.Campioni.Count > 0)
                Esegui(c, t, "INSERT INTO CampioniSerie (SerieId, Dati, VersioneFormato) VALUES ($id, $d, $v)",
                    ("$id", id), ("$d", CodificaCampioni.Comprimi(s.Campioni)), ("$v", CodificaCampioni.Versione));
            InserisciRipetizioni(c, t, id, s.Ripetizioni);
            if (a.DivisaDa is { } origine) CopiaVideo(c, t, origine, id);
        }

        foreach (var p in k.Profili ?? [])
        {
            if (p.CaricoVelocita is { } cv) RiscriviProfilo(c, t, p.ProfiloId, cv, p.ForzaVelocita);
            else Esegui(c, t, "DELETE FROM ProfiloCaricoVelocita WHERE Id = $id", ("$id", p.ProfiloId));
        }

        t.Commit();
    }

    /// <summary>
    /// Sposta di un posto (passo +1 o -1) le serie della sessione dopo la posizione indicata. In due tempi, passando dai
    /// negativi, perché l'Ordine è unico nella sessione e SQLite lo controlla riga per riga.
    /// </summary>
    private static void Scala(SqliteConnection c, SqliteTransaction t, long sessioneId, long dopo, int passo)
    {
        Esegui(c, t, "UPDATE Serie SET Ordine = -(Ordine + $p) WHERE SessioneId = $s AND Ordine > $o",
            ("$p", passo), ("$s", sessioneId), ("$o", dopo));
        Esegui(c, t, "UPDATE Serie SET Ordine = -Ordine WHERE SessioneId = $s AND Ordine < 0", ("$s", sessioneId));
    }

    private static int Esegui(SqliteConnection c, SqliteTransaction t, string sql, params (string, object?)[] parametri)
    {
        using var cmd = Comando(c, t, sql, parametri);
        return cmd.ExecuteNonQuery();
    }
}
