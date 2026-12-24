using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using static ErgoSpeed.Reports.FormatoReport;

namespace ErgoSpeed.Reports;

/// <summary>
/// Sezione di un profilo (§14): numeri chiave, i quattro grafici, zone, andamento nel tempo e nota sulla quota di massa
/// corporea. È la stessa nel PDF dell'atleta, in quello della sessione e in quello del singolo profilo.
/// </summary>
public static class SezioneProfilo
{
    public static IReadOnlyList<(string, string)> Termini { get; } =
    [
        ("1RM stimato", "il carico massimo sollevabile una volta, calcolato dalla velocità ai carichi provati senza doverlo provare"),
        ("MVT", "la velocità a cui di solito arriva l'ultima ripetizione possibile; serve a stimare l'1RM"),
        ("L0", "il carico a cui la retta carico-velocità arriva a velocità zero: il massimo teorico in isometria, " +
               "cioè tenuto fermo e non sollevato; è un'estrapolazione, sempre più alto dell'1RM"),
        ("R²", "quanto i punti stanno sulla retta, da 0 a 1; sotto 0,90 il profilo è poco affidabile"),
        ("F0 e V0", "la forza massima teorica a velocità zero e la velocità massima teorica senza carico"),
        ("Pmax e carico ottimale", "la potenza più alta che l'atleta può esprimere e il carico a cui la raggiunge"),
        ("Zone", "la velocità attesa a ogni percentuale dell'1RM: aiutano a scegliere il carico guardando la velocità"),
        ("Profondità", "quanto si scende dalla posizione iniziale (in piedi) al punto più basso; la forza dipende dall'angolo " +
                       "al ginocchio, quindi due misure si confrontano solo a profondità simile"),
    ];

    public static void Componi(IContainer contenitore, ProfiliEsercizio g, double r2Minimo) => contenitore.Column(c =>
    {
        var p = g.Ultimo;
        var cv = p.CaricoVelocita;
        var fv = p.ForzaVelocita;
        c.Spacing(8);
        c.Item().Text(g.Esercizio.Nome).Style(StilePdf.Titolo);
        string metrica = cv.Metrica == MetricaPrincipale.Mpv ? "MPV" : "velocità media";
        c.Item().Text($"Profilo del {FormatoReport.Data(p.Data)} · carichi {Num(cv.CaricoMinKg, "0.#")}–{Num(cv.CaricoMaxKg, "0.#")} kg · {metrica}")
            .FontColor(Colors.Grey.Darken1);

        c.Item().Row(r =>
        {
            r.Spacing(6);
            Chiave(r, "1RM stimato", Kg(cv.UnoRmKg), AsseCaricoTotale.ConCorpo(cv.UnoRmKg, g.Esercizio.QuotaMassaCorporea, fv).Trim(' ', '(', ')'));
            Chiave(r, "Carico a velocità 0 (L0)", double.IsFinite(cv.L0Kg) ? $"≈ {Num(cv.L0Kg, "0")} kg" : "–",
                AsseCaricoTotale.ConCorpo(Math.Round(cv.L0Kg), g.Esercizio.QuotaMassaCorporea, fv).Trim(' ', '(', ')'));
            if (fv is null) return;
            Chiave(r, "Potenza massima", $"{Num(fv.PmaxW, "0")} W");
            Chiave(r, "Forza massima (F0)", $"{Num(fv.F0N, "0")} N");
            Chiave(r, "Velocità massima (V0)", $"{Num(fv.V0Ms, "0.00")} m/s");
            Chiave(r, "Carico ottimale", fv.CaricoOttimaleKg >= 0 ? Kg(fv.CaricoOttimaleKg) : "–");
        });

        if (cv.R2 < r2Minimo)
            c.Item().Text($"Attenzione: R² carico-velocità {Num(cv.R2, "0.000")}, sotto {Num(r2Minimo, "0.00")}: profilo poco affidabile.")
                .FontColor(Colors.Orange.Darken2);
        if (fv is null)
            c.Item().Text("Profilo forza-velocità non disponibile per questa sessione.").FontColor(Colors.Grey.Darken1);
        else if (fv.R2 < r2Minimo)
            c.Item().Text($"Attenzione: R² forza-velocità {Num(fv.R2, "0.000")}, sotto {Num(r2Minimo, "0.00")}: indicatori poco affidabili.")
                .FontColor(Colors.Orange.Darken2);

        c.Item().Row(r =>
        {
            r.Spacing(8);
            r.RelativeItem().Image(GraficiReport.CaricoVelocita(cv, AsseCaricoTotale.Corpo(g.Esercizio.QuotaMassaCorporea, fv), g.Esercizio.QuotaMassaCorporea));
            if (fv is not null) r.RelativeItem().Image(GraficiReport.ForzaVelocita(fv, g.Esercizio.QuotaMassaCorporea));
            else r.RelativeItem();
        });
        if (fv is not null)
        {
            c.Item().Row(r =>
            {
                r.Spacing(8);
                r.RelativeItem().Image(GraficiReport.CaricoPotenza(fv, AsseCaricoTotale.Corpo(g.Esercizio.QuotaMassaCorporea, fv), g.Esercizio.QuotaMassaCorporea));
                r.RelativeItem().Image(GraficiReport.PotenzaVelocita(fv));
            });
            c.Item().Image(GraficiReport.Sintesi(fv, AsseCaricoTotale.Corpo(g.Esercizio.QuotaMassaCorporea, fv),
                g.Esercizio.QuotaMassaCorporea));
        }

        if (g.Profondita is { Count: > 0 } profondita)
        {
            c.Item().Text("Profondità per carico").Style(StilePdf.Sottotitolo);
            if (p.Profondita is { } filtro)
                c.Item().Text($"Profilo creato solo con le ripetizioni scese tra {Num(filtro.MinMm, "0")} e {Num(filtro.MaxMm, "0")} mm.");
            var fuori = ControlloProfondita.FuoriTolleranza(profondita.Select(x => x.MediaMm).ToList(), g.TolleranzaProfonditaMm)
                .ToHashSet();
            c.Item().Element(x => StilePdf.Tabella(x, ["Carico", "Profondità media", "Da – a", "Ripetizioni", ""],
                profondita.Select((d, i) => ((IReadOnlyList<string>)
                [
                    Kg(d.CaricoKg), $"{Num(d.MediaMm, "0")} mm", $"{Num(d.MinMm, "0")}–{Num(d.MaxMm, "0")} mm",
                    $"{d.Ripetizioni}", fuori.Contains(i) ? "diversa" : "",
                ], false))));
            if (fuori.Count > 0)
                c.Item().Text($"Attenzione: la profondità di alcuni carichi si scosta dalla mediana " +
                              $"({Num(ControlloProfondita.Mediana(profondita.Select(x => x.MediaMm)), "0")} mm) di più di " +
                              $"± {Num(g.TolleranzaProfonditaMm, "0")} mm: il profilo mescola movimenti diversi.")
                    .FontColor(Colors.Orange.Darken2);
        }

        c.Item().Text("Zone di carico").Style(StilePdf.Sottotitolo);
        c.Item().Element(x => StilePdf.Tabella(x, ["% 1RM", "Carico", "Velocità attesa"],
            cv.TabellaZone().Select(z => ((IReadOnlyList<string>)
                [$"{z.Percentuale}%", Kg(z.CaricoKg), $"{Num(z.VelocitaMs, "0.00")} m/s"], false))));

        c.Item().Text("Andamento nel tempo").Style(StilePdf.Sottotitolo);
        if (g.Storia.Count >= 2)
        {
            c.Item().Image(GraficiReport.Andamento("1RM stimato", "kg",
                g.Storia.Select(x => (x.Data, x.CaricoVelocita.UnoRmKg)).ToList()));
            c.Item().Element(x => StilePdf.Tabella(x, ["Data", "1RM", "F0 (N/kg)", "V0 (m/s)", "Pmax (W/kg)"],
                g.Storia.Select(x => ((IReadOnlyList<string>)
                [
                    FormatoReport.Data(x.Data), Kg(x.CaricoVelocita.UnoRmKg), Num(x.ForzaVelocita?.F0NKg ?? double.NaN, "0.0"),
                    Num(x.ForzaVelocita?.V0Ms ?? double.NaN, "0.00"), Num(x.ForzaVelocita?.PmaxWKg ?? double.NaN, "0.0"),
                ], false))));
        }
        else
        {
            c.Item().Text("Un solo profilo per questo esercizio: l'andamento nel tempo comparirà dal secondo.")
                .FontColor(Colors.Grey.Darken1);
        }

        string nota = g.Esercizio.QuotaMassaCorporea > 0
            ? $"Nella forza è compreso il {Num(g.Esercizio.QuotaMassaCorporea * 100, "0")}% della massa corporea dell'atleta" +
              (fv is not null ? $" ({Kg(fv.MassaCorporeaKg)} nel profilo)" : "") + ", oltre al carico."
            : "La forza considera solo il carico sollevato: per questo esercizio la massa corporea non conta (quota 0%).";
        c.Item().Text(nota).FontSize(8.5f).FontColor(Colors.Grey.Darken1);
    });

    /// <summary>Riquadro con etichetta e valore; la nota, se c'è, va in piccolo sotto il valore.</summary>
    private static void Chiave(RowDescriptor riga, string etichetta, string valore, string nota = "") =>
        riga.RelativeItem().Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(6).Column(c =>
        {
            c.Item().Text(etichetta).FontSize(8.5f).FontColor(Colors.Grey.Darken1);
            c.Item().Text(valore).FontSize(15).SemiBold();
            if (nota.Length > 0) c.Item().Text(nota).FontSize(8.5f).FontColor(Colors.Grey.Darken1);
        });
}
