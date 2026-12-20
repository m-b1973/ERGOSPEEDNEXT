using ErgoSpeed.Analysis.Metriche;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ErgoSpeed.Reports;

/// <summary>Guida alle metriche stampabile (§13 punto 6), divisa per gruppo.</summary>
public static class PdfGuida
{
    public static byte[] Crea(IEnumerable<DefinizioneMetrica> metriche)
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
                if (gruppi.Count == 0) colonna.Item().Text("Nessuna metrica corrisponde alla ricerca.");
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
            });
            StilePdf.PiePagina(pagina);
        })).GeneratePdf();
    }

    public static void Salva(IEnumerable<DefinizioneMetrica> metriche, string percorso) =>
        File.WriteAllBytes(percorso, Crea(metriche));
}
