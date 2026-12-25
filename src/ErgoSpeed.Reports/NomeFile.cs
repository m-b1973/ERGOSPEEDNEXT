using System.Globalization;
using ErgoSpeed.Data;

namespace ErgoSpeed.Reports;

/// <summary>Nomi proposti nella finestra "Salva con nome", senza caratteri vietati da Windows.</summary>
public static class NomeFile
{
    public static string Pulito(string testo)
    {
        var vietati = Path.GetInvalidFileNameChars();
        string pulito = new string(testo.Select(c => vietati.Contains(c) ? '-' : c).ToArray()).Trim().TrimEnd('.');
        return pulito.Length == 0 ? "ErgoSpeed" : pulito;
    }

    /// <summary>Atleta, data e ora della sessione, seguiti da coda (ad esempio ".pdf" o " serie 2 campioni.csv").</summary>
    public static string Sessione(RiepilogoSessione s, string coda) =>
        Pulito($"{s.NomeAtleta} {s.DataOra.ToString("yyyy-MM-dd HH.mm", CultureInfo.InvariantCulture)}") + coda;

    /// <summary>Nome del video di una serie, senza estensione: atleta, data e ora, serie, esercizio e carico.</summary>
    public static string Video(RiepilogoSessione s, RiepilogoSerie serie) =>
        Pulito(Sessione(s, $" serie {serie.Ordine} {serie.NomeEsercizio} " +
                           $"{serie.CaricoKg.ToString("0.##", CultureInfo.GetCultureInfo("it-IT"))} kg"));

    public static string Atleta(Atleta a, DateTime giorno, string coda) =>
        Pulito($"{a.NomeCompleto} profili {Giorno(giorno)}") + coda;

    public static string Profilo(Atleta a, string esercizio, DateTime data, string coda) =>
        Pulito($"{a.NomeCompleto} profilo {esercizio} {Giorno(data)}") + coda;

    public static string Periodo(string? atleta, DateTime? da, DateTime? a, string coda) =>
        Pulito($"sessioni {atleta ?? "tutti gli atleti"}" + (da is { } d ? $" dal {Giorno(d)}" : "") +
               (a is { } fine ? $" al {Giorno(fine)}" : "")) + coda;

    private static string Giorno(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
