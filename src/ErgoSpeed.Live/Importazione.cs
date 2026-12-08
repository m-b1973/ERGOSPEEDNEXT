using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Formati;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;

namespace ErgoSpeed.Live;

public sealed record EsitoImportazione(long SessioneId, IReadOnlyList<long> Serie, int Ripetizioni);

/// <summary>
/// Importazione dei file del vecchio ErgoSpeed (§14). I file si aprono solo in lettura. Il grezzo viene rianalizzato
/// con il nuovo algoritmo; il riepilogo si copia così com'è (velocità media, nessuna MPV) e resta marcato come importato.
/// Se qualcosa non riesce l'archivio resta com'era.
/// </summary>
public sealed partial class Importazione(Archivio archivio)
{
    public const string GiaImportatoMessaggio = "Questo file è già stato importato.";

    [GeneratedRegex(@"(\d{4})[ _-](\d{2})[ _-](\d{2})(?:[ _-](\d{2})[ _-](\d{2})[ _-](\d{2}))?")]
    private static partial Regex DataNelNome();

    /// <summary>Data e ora scritte nel nome del file dal vecchio programma ("squat 2024 11 02 13 14 31.csv").</summary>
    public static DateTime? DataDalNome(string percorso)
    {
        var m = DataNelNome().Match(Path.GetFileNameWithoutExtension(percorso));
        if (!m.Success) return null;
        int N(int g) => m.Groups[g].Success ? int.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture) : 0;
        try
        {
            return new DateTime(N(1), N(2), N(3), N(4), N(5), N(6));
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    public EsitoImportazione ImportaGrezzo(string percorso, Atleta atleta, double massaCorporeaKg, Esercizio esercizio,
        double caricoKg, DateTime dataOra, Preferenze preferenze, bool ancheSeGiaImportato = false)
    {
        Archivio.ValidaMassa(massaCorporeaKg);
        if (!(caricoKg >= 0 && caricoKg <= 1000)) throw new ArgumentException("Carico non valido: inserire un valore tra 0 e 1000 kg.");
        var (completo, impronta) = ControllaFile(percorso, ancheSeGiaImportato);

        var campioni = FormatoErgoSpeed.LeggiFileGrezzo(completo);
        var parametri = ParametriEsercizio.Da(esercizio, archivio.LeggiRilevamento());
        double massaSistema = caricoKg + esercizio.QuotaMassaCorporea * massaCorporeaKg;
        var misure = AnalisiSerie.Analizza(campioni, parametri, massaSistema);
        if (misure.Count == 0)
            throw new InvalidOperationException("Nessuna ripetizione trovata nel file: controlla esercizio e verso del movimento.");

        double soglia = archivio.SogliaPerdita(atleta.Id, esercizio, preferenze.SogliaPerdita);
        var impostazioni = new ImpostazioniSerie(parametri, caricoKg, massaSistema, preferenze.Metrica, new ImpostazioniPerdita(soglia));
        var valutate = ValutazionePerdita.Valuta(misure, new HashSet<int>(), impostazioni);
        var serie = new SerieDaSalvare(0, esercizio.Id, caricoKg, StatoSerie.Completa, "serie", soglia, preferenze.Metrica,
            campioni, Archiviate(valutate), OrigineSerie.ImportataGrezza, completo, impronta);
        return Salva(completo, atleta, massaCorporeaKg, dataOra, [serie]);
    }

    public EsitoImportazione ImportaRiepilogo(string percorso, Atleta atleta, double massaCorporeaKg, Esercizio esercizio,
        DateTime dataOra, Preferenze preferenze, bool ancheSeGiaImportato = false)
    {
        Archivio.ValidaMassa(massaCorporeaKg);
        var (completo, impronta) = ControllaFile(percorso, ancheSeGiaImportato);
        var riepilogo = FormatoRiepilogo.LeggiFile(completo);

        double soglia = archivio.SogliaPerdita(atleta.Id, esercizio, preferenze.SogliaPerdita);
        const MetricaPrincipale metrica = MetricaPrincipale.VelocitaMedia;
        var elenco = new List<SerieDaSalvare>();
        foreach (var gruppo in Serie(riepilogo.Righe))
        {
            double carico = gruppo[0].CaricoKg;
            double massaSistema = carico + esercizio.QuotaMassaCorporea * massaCorporeaKg;
            var impostazioni = new ImpostazioniSerie(new ParametriRilevamento(), carico, massaSistema, metrica,
                new ImpostazioniPerdita(soglia));
            var valutate = ValutazionePerdita.Valuta(gruppo.Select(r => r.Misure).ToList(), new HashSet<int>(), impostazioni);
            elenco.Add(new SerieDaSalvare(0, esercizio.Id, carico, StatoSerie.Completa, "importato", soglia, metrica,
                [], Archiviate(valutate), OrigineSerie.ImportataRiepilogo, completo, impronta));
        }
        return Salva(completo, atleta, massaCorporeaKg, dataOra, elenco);
    }

    /// <summary>True se questo file, o una sua copia con lo stesso contenuto, è già stato importato.</summary>
    public bool GiaImportato(string percorso)
    {
        string completo = Path.GetFullPath(percorso);
        return archivio.GiaImportato(completo, Impronta(completo));
    }

    /// <summary>Una nuova serie comincia quando cambia il carico o quando il numero di ripetizione riparte.</summary>
    private static List<List<RigaRiepilogo>> Serie(IReadOnlyList<RigaRiepilogo> righe)
    {
        var elenco = new List<List<RigaRiepilogo>>();
        foreach (var riga in righe)
        {
            var ultima = elenco.Count > 0 ? elenco[^1] : null;
            if (ultima is null || ultima[^1].CaricoKg != riga.CaricoKg || riga.Misure.Numero <= ultima[^1].Misure.Numero)
                elenco.Add([riga]);
            else
                ultima.Add(riga);
        }
        return elenco;
    }

    private (string Completo, string Impronta) ControllaFile(string percorso, bool ancheSeGiaImportato)
    {
        string completo = Path.GetFullPath(percorso);
        string impronta = Impronta(completo);
        if (!ancheSeGiaImportato && archivio.GiaImportato(completo, impronta))
            throw new InvalidOperationException(GiaImportatoMessaggio);
        return (completo, impronta);
    }

    /// <summary>SHA-256 del contenuto: riconosce lo stesso file copiato in un'altra cartella. Solo lettura.</summary>
    private static string Impronta(string percorso)
    {
        using var flusso = new FileStream(percorso, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Convert.ToHexString(SHA256.HashData(flusso));
    }

    /// <summary>Sessione e serie; se una serie non si salva, la sessione appena creata viene tolta.</summary>
    private EsitoImportazione Salva(string file, Atleta atleta, double massa, DateTime dataOra, IReadOnlyList<SerieDaSalvare> elenco)
    {
        long sessione = archivio.CreaSessione(atleta.Id, dataOra, massa, TipoSessione.Allenamento,
            $"Importata da {Path.GetFileName(file)}");
        try
        {
            var id = elenco.Select(s => archivio.SalvaSerie(s with { SessioneId = sessione })).ToList();
            return new EsitoImportazione(sessione, id, elenco.Sum(s => s.Ripetizioni.Count));
        }
        catch
        {
            archivio.EliminaSessione(sessione);
            throw;
        }
    }

    private static List<RipetizioneArchiviata> Archiviate(IEnumerable<RipetizioneDalVivo> ripetizioni) =>
        ripetizioni.Select(r => new RipetizioneArchiviata(r.Misure, r.Esclusa, r.Perdita?.Perdita)).ToList();
}
