using ErgoSpeed.Analysis.Metriche;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ErgoSpeed.Reports;

/// <summary>Guida alle metriche stampabile (§13 punto 6), divisa per gruppo.</summary>
public static class PdfGuida
{
    public static byte[] Crea(IEnumerable<DefinizioneMetrica> metriche, IReadOnlyList<CapitoloGuida>? capitoli = null)
    {
        Licenza.Imposta();
        var elenco = metriche.ToList();
        var gruppi = elenco.GroupBy(m => m.Gruppo).OrderBy(g => g.Key).ToList();
        var figure = FigureGuida.PerGruppo(elenco);
        return Document.Create(documento => documento.Page(pagina =>
        {
            StilePdf.Pagina(pagina, PageSizes.A4);
            pagina.Header().Text("Guida alle metriche di ErgoSpeed Next").FontSize(20).SemiBold();
            pagina.Content().PaddingVertical(8).Column(colonna =>
            {
                colonna.Spacing(8);
                if (gruppi.Count == 0 && capitoli is not { Count: > 0 }) colonna.Item().Text("Nessuna metrica corrisponde alla ricerca.");
                foreach (var g in gruppi)
                {
                    // il titolo del gruppo sta sempre sulla pagina del suo primo grafico
                    colonna.Item().ShowEntire().PaddingTop(6).Column(c =>
                    {
                        c.Item().Text(CatalogoMetriche.NomeGruppo(g.Key)).Style(StilePdf.Titolo);
                        foreach (var f in figure[g.Key].Take(1)) c.Item().Image(f.Png).FitWidth();
                    });
                    foreach (var f in figure[g.Key].Skip(1)) colonna.Item().Image(f.Png).FitWidth();
                    foreach (var m in g)
                    {
                        colonna.Item().EnsureSpace(70).Column(c =>
                        {
                            c.Item().Text(m.Intestazione).Style(StilePdf.Sottotitolo);
                            c.Item().Text(m.Spiegazione);
                            c.Item().Text(m.Dettagli);
                            c.Item().Text(t => { t.Span("Come si calcola: ").SemiBold(); t.Span(m.Formula); });
                            if (m.Esempio.Length > 0) c.Item().Text(t => { t.Span("Esempio: ").SemiBold(); t.Span(m.Esempio); });
                            c.Item().Text(t => { t.Span("Come leggerla: ").SemiBold(); t.Span(m.ComeLeggere); });
                            c.Item().Text($"Dove compare: {m.DoveCompare}").FontColor(Colors.Grey.Darken1);
                            if (m.Affidabilita is { } a) c.Item().Text($"Affidabilità: {a}").FontColor(Colors.Orange.Darken2);
                        });
                    }
                }
                if (capitoli is { Count: > 0 }) Capitoli(colonna, capitoli, nuovaPagina: gruppi.Count > 0);
            });
            StilePdf.PiePagina(pagina);
        })).GeneratePdf();
    }

    private static void Capitoli(ColumnDescriptor colonna, IReadOnlyList<CapitoloGuida> capitoli, bool nuovaPagina)
    {
        if (nuovaPagina) colonna.Item().PageBreak();
        colonna.Item().Text(CapitoliGuida.Titolo).Style(StilePdf.Titolo);
        colonna.Item().Text(CapitoliGuida.Introduzione);
        foreach (var c in capitoli)
        {
            colonna.Item().EnsureSpace(90).PaddingTop(6).Column(d =>
            {
                d.Spacing(3);
                d.Item().Text(c.Titolo).Style(StilePdf.Sottotitolo);
                foreach (string paragrafo in c.Testo.Split('\n')) d.Item().Text(paragrafo);
            });
            foreach (var f in c.Figure) colonna.Item().Image(f.Png).FitWidth();
            colonna.Item().Column(d =>
            {
                Elenco(d, "Vantaggi", c.Pro, Colors.Green.Darken2);
                Elenco(d, "Svantaggi e limiti", c.Contro, Colors.Orange.Darken2);
                d.Item().PaddingTop(3).Text(t => { t.Span("Scelta: ").SemiBold(); t.Span(c.Scelta); });
            });
        }
        var fonti = CapitoliGuida.FontiCitate(capitoli);
        if (fonti.Count == 0) return;
        colonna.Item().EnsureSpace(60).PaddingTop(6).Text("Bibliografia").Style(StilePdf.Sottotitolo);
        foreach (var f in fonti) colonna.Item().Text(f.Citazione).FontSize(9);
    }

    private static void Elenco(ColumnDescriptor colonna, string titolo, IReadOnlyList<string> voci, Color colore) =>
        colonna.Item().PaddingTop(3).ShowEntire().Column(d =>
        {
            d.Item().Text(titolo).SemiBold().FontColor(colore);
            foreach (string v in voci) d.Item().PaddingLeft(8).Text($"• {v}");
        });

    public static void Salva(IEnumerable<DefinizioneMetrica> metriche, string percorso, IReadOnlyList<CapitoloGuida>? capitoli = null) =>
        File.WriteAllBytes(percorso, Crea(metriche, capitoli));
}
