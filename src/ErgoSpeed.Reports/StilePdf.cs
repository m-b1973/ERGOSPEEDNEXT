using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ErgoSpeed.Reports;

/// <summary>Stile comune dei PDF: pagina, titoli, tabelle, glossario, piè di pagina.</summary>
internal static class StilePdf
{
    public static readonly TextStyle Titolo = TextStyle.Default.FontSize(16).SemiBold();
    public static readonly TextStyle Sottotitolo = TextStyle.Default.FontSize(12).SemiBold();

    public static void Pagina(PageDescriptor pagina, PageSize formato)
    {
        pagina.Size(formato);
        pagina.Margin(1.3f, Unit.Centimetre);
        pagina.DefaultTextStyle(t => t.FontSize(9.5f));
    }

    public static void PiePagina(PageDescriptor pagina) =>
        pagina.Footer().AlignCenter().Text(t =>
        {
            t.DefaultTextStyle(s => s.FontSize(8).FontColor(Colors.Grey.Darken1));
            t.Span("ErgoSpeed Next · pagina ");
            t.CurrentPageNumber();
            t.Span(" di ");
            t.TotalPages();
        });

    /// <summary>
    /// Tabella con intestazione grigia; le righe attenuate (ripetizioni escluse) sono in grigio. Con molte colonne
    /// dimensioneIntestazione (pt) rimpicciolisce le intestazioni perché non vadano a capo a metà parola.
    /// </summary>
    public static void Tabella(IContainer contenitore, IReadOnlyList<string> intestazioni,
        IEnumerable<(IReadOnlyList<string> Valori, bool Attenuata)> righe, float? dimensioneIntestazione = null) =>
        contenitore.Table(t =>
        {
            t.ColumnsDefinition(d =>
            {
                // con l'intestazione rimpicciolita la larghezza segue la parola più lunga, altrimenti colonne uguali
                foreach (var testo in intestazioni)
                    d.RelativeColumn(dimensioneIntestazione is null ? 1 : Math.Max(10, testo.Split(' ').Max(p => p.Length)));
            });
            t.Header(h =>
            {
                foreach (var testo in intestazioni)
                {
                    var t = h.Cell().Element(CellaIntestazione).Text(testo).SemiBold();
                    if (dimensioneIntestazione is { } d) t.FontSize(d);
                }
            });
            foreach (var (valori, attenuata) in righe)
            {
                foreach (var valore in valori)
                {
                    var testo = t.Cell().Element(Cella).Text(valore);
                    if (attenuata) testo.FontColor(Colors.Grey.Medium);
                }
            }
        });

    public static void Glossario(IContainer contenitore, IReadOnlyList<(string Termine, string Spiegazione)> voci) =>
        contenitore.Background(Colors.Grey.Lighten4).Padding(8).Column(c =>
        {
            c.Spacing(3);
            c.Item().Text("Cosa significano i numeri").Style(Sottotitolo);
            foreach (var (termine, spiegazione) in voci)
            {
                c.Item().Text(t =>
                {
                    t.Span(termine + ": ").SemiBold();
                    t.Span(spiegazione);
                });
            }
        });

    private static IContainer Cella(IContainer c) =>
        c.BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(2).PaddingHorizontal(3);

    private static IContainer CellaIntestazione(IContainer c) =>
        c.Background(Colors.Grey.Lighten3).PaddingVertical(3).PaddingHorizontal(3);
}
