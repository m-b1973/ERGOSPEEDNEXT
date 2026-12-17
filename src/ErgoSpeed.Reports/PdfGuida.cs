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
        var gruppi = metriche.GroupBy(m => m.Gruppo).OrderBy(g => g.Key).ToList();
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
                    colonna.Item().PaddingTop(6).Text(CatalogoMetriche.NomeGruppo(g.Key)).Style(StilePdf.Titolo);
                    foreach (var m in g)
                    {
                        colonna.Item().EnsureSpace(70).Column(c =>
                        {
                            c.Item().Text(m.Intestazione).Style(StilePdf.Sottotitolo);
                            c.Item().Text(m.Spiegazione);
                            c.Item().Text(m.Dettagli);
                            c.Item().Text(t => { t.Span("Come si calcola: ").SemiBold(); t.Span(m.Formula); });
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
