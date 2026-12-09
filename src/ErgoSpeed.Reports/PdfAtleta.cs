using ErgoSpeed.Analysis.Ripetizioni;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using static ErgoSpeed.Reports.FormatoReport;

namespace ErgoSpeed.Reports;

/// <summary>PDF dei profili dell'atleta (§14): numeri chiave e grafici per esercizio, andamento nel tempo, glossario.</summary>
public static class PdfAtleta
{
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
                    colonna.Item().Element(c => SezioneProfilo.Componi(c, gruppo, r2Minimo));
                }
                colonna.Item().EnsureSpace(130).Element(c => StilePdf.Glossario(c, SezioneProfilo.Termini));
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
}
