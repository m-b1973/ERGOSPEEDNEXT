using System.Globalization;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.Data;

/// <summary>Un video collegato a una serie: nell'archivio c'è solo il percorso, il file sta nella cartella dei video.</summary>
public sealed record VideoCollegato(long Id, long SerieId, string Percorso)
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
        using var cmd = Comando(c, null, "SELECT Id, SerieId, Percorso FROM VideoSerie WHERE SerieId = $s ORDER BY Id", ("$s", serieId));
        using var r = cmd.ExecuteReader();
        var elenco = new List<VideoCollegato>();
        while (r.Read()) elenco.Add(new VideoCollegato(r.GetInt64(0), r.GetInt64(1), r.GetString(2)));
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

    /// <summary>Toglie il collegamento: il file non viene toccato.</summary>
    public void ScollegaVideo(long videoId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, "DELETE FROM VideoSerie WHERE Id = $id", ("$id", videoId));
        cmd.ExecuteNonQuery();
    }

    /// <summary>I video di una serie anche a un'altra: il filmato riprende tutte le parti di una serie divisa.</summary>
    private static void CopiaVideo(SqliteConnection c, SqliteTransaction t, long da, long a) =>
        Esegui(c, t, "INSERT OR IGNORE INTO VideoSerie (SerieId, Percorso, Aggiunto) " +
                     "SELECT $a, Percorso, Aggiunto FROM VideoSerie WHERE SerieId = $da ORDER BY Id", ("$a", a), ("$da", da));
}
