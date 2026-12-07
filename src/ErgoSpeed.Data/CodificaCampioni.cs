using System.IO.Compression;
using ErgoSpeed.Analysis;

namespace ErgoSpeed.Data;

/// <summary>
/// Campioni grezzi di una serie nel database. Versione 1: numero di campioni (int32), poi le coppie
/// (tempo s, posizione mm) come double, il tutto compresso con Deflate.
/// </summary>
public static class CodificaCampioni
{
    public const int Versione = 1;

    public static byte[] Comprimi(IReadOnlyList<Campione> campioni)
    {
        using var uscita = new MemoryStream();
        using (var deflate = new DeflateStream(uscita, CompressionLevel.Optimal, leaveOpen: true))
        using (var scrittore = new BinaryWriter(deflate))
        {
            scrittore.Write(campioni.Count);
            foreach (var c in campioni)
            {
                scrittore.Write(c.TempoS);
                scrittore.Write(c.PosizioneMm);
            }
        }
        return uscita.ToArray();
    }

    public static IReadOnlyList<Campione> Decomprimi(byte[] dati, int versione)
    {
        if (versione != Versione) throw new NotSupportedException($"Formato dei campioni non supportato (versione {versione}).");
        using var lettore = new BinaryReader(new DeflateStream(new MemoryStream(dati), CompressionMode.Decompress));
        int quanti = lettore.ReadInt32();
        var campioni = new Campione[quanti];
        for (int i = 0; i < quanti; i++) campioni[i] = new Campione(lettore.ReadDouble(), lettore.ReadDouble());
        return campioni;
    }
}
