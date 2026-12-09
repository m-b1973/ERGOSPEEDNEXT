using QuestPDF.Fluent;
using QuestPDF.Helpers;

namespace ErgoSpeed.Reports;

/// <summary>PDF di un solo profilo (pulsante della schermata Profili): la sezione del profilo e il glossario.</summary>
public static class PdfProfilo
{
    public static byte[] Crea(DatiProfilo dati, double r2Minimo)
    {
        Licenza.Imposta();
        return Document.Create(documento => documento.Page(pagina =>
        {
            StilePdf.Pagina(pagina, PageSizes.A4);
            pagina.Header().Column(c =>
            {
                c.Item().Text($"Profilo di {dati.Atleta.NomeCompleto}").FontSize(20).SemiBold();
                c.Item().Text($"report del {FormatoReport.Data(dati.Generato)}").FontSize(11);
            });
            pagina.Content().PaddingVertical(8).Column(colonna =>
            {
                colonna.Spacing(10);
                colonna.Item().Element(c => SezioneProfilo.Componi(c, dati.Profilo, r2Minimo));
                colonna.Item().EnsureSpace(130).Element(c => StilePdf.Glossario(c, SezioneProfilo.Termini));
            });
            StilePdf.PiePagina(pagina);
        })).GeneratePdf();
    }

    public static void Salva(DatiProfilo dati, double r2Minimo, string percorso) =>
        File.WriteAllBytes(percorso, Crea(dati, r2Minimo));
}
