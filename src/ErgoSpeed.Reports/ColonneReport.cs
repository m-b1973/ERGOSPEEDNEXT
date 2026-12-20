using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;

namespace ErgoSpeed.Reports;

/// <summary>Colonna di un'esportazione: il valore è double (NaN = cella vuota), string o DateTime.</summary>
public sealed record Colonna<T>(string Intestazione, Func<T, object> Valore);

/// <summary>Una ripetizione con la sua serie e la sua sessione.</summary>
public sealed record RigaEsportata(DatiSessione Sessione, SerieReport Serie, RipetizioneArchiviata Ripetizione,
    ContestoMetrica Contesto)
{
    public Ripetizione Misure => Ripetizione.Misure;
}

/// <summary>Colonne comuni a CSV ed Excel (§14): identità della ripetizione e tutte le metriche dell'elenco unico (§8).</summary>
public static class ColonneReport
{
    // prima di Ripetizioni: i campi statici si inizializzano nell'ordine in cui sono scritti
    private static readonly HashSet<string> DiTuttaLaRipetizione =
        ["rapporto_ecc_conc", "pausa", "tempo_sotto_tensione", "perdita", "percentuale_1rm", "ripetizioni_rimaste"];

    public static IReadOnlyList<Colonna<RigaEsportata>> Ripetizioni { get; } =
    [
        new("Data", r => r.Sessione.Sessione.DataOra),
        new("Atleta", r => r.Sessione.Sessione.NomeAtleta),
        new("Massa corporea (kg)", r => r.Sessione.Sessione.MassaCorporeaKg),
        new("Esercizio", r => r.Serie.Esercizio),
        new("Serie", r => (double)r.Serie.Serie.Ordine),
        new("Carico (kg)", r => r.Serie.Serie.CaricoKg),
        new("Rip.", r => (double)r.Misure.Numero),
        new("Esclusa", r => r.Ripetizione.Esclusa ? "sì" : "no"),
        .. CatalogoMetriche.DiRipetizione
            .OrderBy(m => (int)Blocco(m)) // stabile: dentro ogni blocco resta l'ordine del catalogo
            .Select(m => new Colonna<RigaEsportata>(m.Intestazione, r => m.Valore!(r.Contesto))),
    ];

    public enum BloccoEsportazione { Concentrica, Eccentrica, Ripetizione }

    /// <summary>
    /// Nell'esportazione delle ripetizioni prima tutte le metriche della salita (concentriche), poi tutte quelle della
    /// discesa (eccentriche), infine quelle dell'intera ripetizione (rapporto, fase isometrica, perdita, stime).
    /// </summary>
    public static BloccoEsportazione Blocco(DefinizioneMetrica m) =>
        m.Id.EndsWith("_ecc", StringComparison.Ordinal) ? BloccoEsportazione.Eccentrica
        : DiTuttaLaRipetizione.Contains(m.Id) ? BloccoEsportazione.Ripetizione
        : BloccoEsportazione.Concentrica;

    public static IReadOnlyList<Colonna<RigaProfiloReport>> Profili { get; } =
    [
        new("Atleta", r => r.Atleta),
        new("Esercizio", r => r.Esercizio),
        new("Data", r => r.Profilo.Data),
        new("Metrica", r => r.Profilo.CaricoVelocita.Metrica == MetricaPrincipale.Mpv ? "MPV" : "V media"),
        new("1RM (kg)", r => r.Profilo.CaricoVelocita.UnoRmKg),
        new("R² carico-velocità", r => r.Profilo.CaricoVelocita.R2),
        new("MVT (m/s)", r => r.Profilo.CaricoVelocita.MvtMs),
        new("Carico min (kg)", r => r.Profilo.CaricoVelocita.CaricoMinKg),
        new("Carico max (kg)", r => r.Profilo.CaricoVelocita.CaricoMaxKg),
        new("F0 (N)", r => r.Profilo.ForzaVelocita?.F0N ?? double.NaN),
        new("F0 (N/kg)", r => r.Profilo.ForzaVelocita?.F0NKg ?? double.NaN),
        new("V0 (m/s)", r => r.Profilo.ForzaVelocita?.V0Ms ?? double.NaN),
        new("Pmax (W)", r => r.Profilo.ForzaVelocita?.PmaxW ?? double.NaN),
        new("Pmax (W/kg)", r => r.Profilo.ForzaVelocita?.PmaxWKg ?? double.NaN),
        new("Sfv (N·s/m)", r => r.Profilo.ForzaVelocita?.Sfv ?? double.NaN),
        new("Carico ottimale (kg)", r => r.Profilo.ForzaVelocita?.CaricoOttimaleKg ?? double.NaN),
        new("R² forza-velocità", r => r.Profilo.ForzaVelocita?.R2 ?? double.NaN),
    ];

    public static IEnumerable<RigaEsportata> Righe(IEnumerable<DatiSessione> sessioni) =>
        from s in sessioni
        from serie in s.Serie
        from x in serie.Serie.Ripetizioni.Select((r, i) => (r, i))
        select new RigaEsportata(s, serie, x.r, serie.Contesti[x.i]);
}
