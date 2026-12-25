using System.Globalization;
using ErgoSpeed.Analysis.Video;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.Data;

/// <summary>Un video collegato a una serie: nell'archivio c'è solo il percorso, il file sta nella cartella dei video.</summary>
public sealed record VideoCollegato(long Id, long SerieId, string Percorso, SincroniaVideo? Sincronia = null, int Rotazione = 0)
{
    public string Nome => Path.GetFileName(Percorso);
}

public sealed partial class Archivio
{
    private const string ChiaveVideo = "CartellaVideo";

    /// <summary>La cartella dei video: quella scelta nelle impostazioni, altrimenti "ErgoSpeed Next" nei Video dell'utente.</summary>
    public string LeggiCartellaVideo() =>
        LeggiImpostazione(ChiaveVideo) is { Length: > 0 } scelta ? scelta : CartellaVideo.Predefinita;

    public void ScriviCartellaVideo(string cartella)
    {
        if (!Path.IsPathFullyQualified(cartella)) throw new ArgumentException("Cartella dei video non valida.");
        ScriviImpostazione(ChiaveVideo, cartella);
    }

    public IReadOnlyList<VideoCollegato> VideoDellaSerie(long serieId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, 
            "SELECT Id, SerieId, Percorso, Video1S, Serie1S, Video2S, Serie2S, Rotazione FROM VideoSerie WHERE SerieId = $s ORDER BY Id", ("$s", serieId));
        using var r = cmd.ExecuteReader();
        var elenco = new List<VideoCollegato>();
        while (r.Read())
        {
            PuntoSincronia? Punto(int i) => r.IsDBNull(i) || r.IsDBNull(i + 1) ? null : new PuntoSincronia(r.GetDouble(i), r.GetDouble(i + 1));
            elenco.Add(new VideoCollegato(r.GetInt64(0), r.GetInt64(1), r.GetString(2),
                Punto(3) is { } primo ? new SincroniaVideo(primo, Punto(5)) : null, r.GetInt32(7)));
        }
        return elenco;
    }

    /// <summary>Collega il video alla serie; se è già collegato non cambia nulla.</summary>
    public void CollegaVideo(long serieId, string percorso)
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            "INSERT INTO VideoSerie (SerieId, Percorso, Aggiunto) VALUES ($s, $p, $a) ON CONFLICT (SerieId, Percorso) DO NOTHING",
            ("$s", serieId), ("$p", percorso), ("$a", DateTime.Now.ToString(FormatoDataOra, CultureInfo.InvariantCulture)));
        cmd.ExecuteNonQuery();
    }

    /// <summary>Come il tempo del video corrisponde a quello della serie; null = da sincronizzare.</summary>
    public void SalvaSincronia(long videoId, SincroniaVideo? s)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, "UPDATE VideoSerie SET Video1S = $v1, Serie1S = $s1, Video2S = $v2, Serie2S = $s2 WHERE Id = $id",
            ("$v1", s?.Primo.VideoS), ("$s1", s?.Primo.SerieS), ("$v2", s?.Secondo?.VideoS), ("$s2", s?.Secondo?.SerieS), ("$id", videoId));
        cmd.ExecuteNonQuery();
    }

    /// <summary>Gradi in senso orario con cui mostrare il video.</summary>
    public void SalvaRotazione(long videoId, int gradi)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, "UPDATE VideoSerie SET Rotazione = $r WHERE Id = $id", ("$r", gradi), ("$id", videoId));
        cmd.ExecuteNonQuery();
    }

    /// <summary>Toglie il collegamento: il file non viene toccato.</summary>
    public void ScollegaVideo(long videoId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, "DELETE FROM VideoSerie WHERE Id = $id", ("$id", videoId));
        cmd.ExecuteNonQuery();
    }

    /// <summary>I video di una serie anche a un'altra: il filmato riprende tutte le parti di una serie divisa, che tengono i tempi di prima.</summary>
    private static void CopiaVideo(SqliteConnection c, SqliteTransaction t, long da, long a) =>
        Esegui(c, t, "INSERT OR IGNORE INTO VideoSerie (SerieId, Percorso, Aggiunto, Video1S, Serie1S, Video2S, Serie2S, Rotazione) " +
                     "SELECT $a, Percorso, Aggiunto, Video1S, Serie1S, Video2S, Serie2S, Rotazione FROM VideoSerie WHERE SerieId = $da ORDER BY Id", ("$a", a), ("$da", da));
}
