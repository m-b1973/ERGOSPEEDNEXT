using ErgoSpeed.Analysis.Ripetizioni;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using static ErgoSpeed.Reports.FormatoReport;

namespace ErgoSpeed.Reports;

/// <summary>PDF dei profili dell'atleta (§14): numeri chiave e grafici per esercizio, andamento nel tempo, glossario.</summary>
public static class PdfAtleta
{
    private static readonly IReadOnlyList<(string, string)> Termini =
    [
        ("1RM stimato", "il carico massimo sollevabile una volta, calcolato dalla velocità ai carichi provati senza doverlo provare"),
        ("MVT", "la velocità a cui di solito arriva l'ultima ripetizione possibile; serve a stimare l'1RM"),
        ("R²", "quanto i punti stanno sulla retta, da 0 a 1; sotto 0,90 il profilo è poco affidabile"),
        ("F0 e V0", "la forza massima teorica a velocità zero e la velocità massima teorica senza carico"),
        ("Pmax e carico ottimale", "la potenza più alta che l'atleta può esprimere e il carico a cui la raggiunge"),
        ("Zone", "la velocità attesa a ogni percentuale dell'1RM: aiutano a scegliere il carico guardando la velocità"),
    ];

    public static byte[] Crea(DatiAtleta dati, double r2Minimo)
    {
        Licenza.Imposta();
        return Document.Create(documento => documento.Page(pagina =>
        {
            StilePdf.Pagina(pagina, PageSizes.A4);
            pagina.Header().Element(c => Intestazione(c, dati));
            pagina.Content().PaddingVertical(8).Column(colonna =>
            {
                colonna.Spacing(10);
                if (dati.Esercizi.Count == 0)
                    colonna.Item().Text("Nessun profilo salvato. Un profilo si crea dalla schermata Profili, da una sessione " +
                                        "con almeno 3 carichi.").FontSize(12);
                for (int i = 0; i < dati.Esercizi.Count; i++)
                {
                    if (i > 0) colonna.Item().PageBreak();
                    var gruppo = dati.Esercizi[i];
                    colonna.Item().Element(c => Esercizio(c, gruppo, r2Minimo));
                }
                colonna.Item().EnsureSpace(130).Element(c => StilePdf.Glossario(c, Termini));
            });
            StilePdf.PiePagina(pagina);
        })).GeneratePdf();
    }

    public static void Salva(DatiAtleta dati, double r2Minimo, string percorso) =>
        File.WriteAllBytes(percorso, Crea(dati, r2Minimo));

    private static void Intestazione(IContainer contenitore, DatiAtleta d) => contenitore.Column(c =>
    {
        c.Item().Text($"Profilo di {d.Atleta.NomeCompleto}").FontSize(20).SemiBold();
        var parti = new List<string>();
        if (!string.IsNullOrWhiteSpace(d.Atleta.Squadra)) parti.Add(d.Atleta.Squadra);
        if (d.MassaCorporeaKg is { } massa) parti.Add($"massa corporea {Kg(massa)}");
        parti.Add($"report del {FormatoReport.Data(d.Generato)}");
        c.Item().Text(string.Join(" · ", parti)).FontSize(11);
    });

    private static void Esercizio(IContainer contenitore, ProfiliEsercizio g, double r2Minimo) => contenitore.Column(c =>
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
            Chiave(r, "1RM stimato", Kg(cv.UnoRmKg));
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
            r.RelativeItem().Image(GraficiReport.CaricoVelocita(cv));
            if (fv is not null) r.RelativeItem().Image(GraficiReport.ForzaVelocita(fv));
            else r.RelativeItem();
        });
        if (fv is not null)
        {
            c.Item().Row(r =>
            {
                r.Spacing(8);
                r.RelativeItem().Image(GraficiReport.CaricoPotenza(fv));
                r.RelativeItem().Image(GraficiReport.PotenzaVelocita(fv));
            });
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

    private static void Chiave(RowDescriptor riga, string etichetta, string valore) =>
        riga.RelativeItem().Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(6).Column(c =>
        {
            c.Item().Text(etichetta).FontSize(8.5f).FontColor(Colors.Grey.Darken1);
            c.Item().Text(valore).FontSize(15).SemiBold();
        });
}
