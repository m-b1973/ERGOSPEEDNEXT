using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using static ErgoSpeed.Reports.FormatoReport;

namespace ErgoSpeed.Reports;

/// <summary>PDF di una sessione (§14): riassunto per l'atleta, poi grafici e tabelle complete per l'allenatore.</summary>
public static class PdfSessione
{
    private static readonly IReadOnlyList<(string, string)> Termini =
    [
        ("MPV", "velocità media della parte di spinta della salita, in m/s: più è alta, più veloce è stato mosso il carico"),
        ("V media e V picco", "velocità media e massima di tutta la salita"),
        ("Perdita", "quanto la ripetizione è più lenta della migliore di riferimento; oltre la soglia conviene fermare la serie"),
        ("Ecc. (discesa)", "la fase eccentrica, cioè la discesa: durata, velocità media e massima. Ecc./Conc. è il tempo " +
                           "di discesa diviso il tempo di salita"),
        ("Potenza", "forza per velocità durante la spinta, in watt"),
        ("Ripetizioni escluse", "scritte in grigio: non contano né per la migliore né per la perdita"),
    ];

    private static readonly IReadOnlyList<string> ColonneRipetizioni =
    [
        "N°", "MPV (m/s)", "V media", "V picco", "Ampiezza (mm)", "Durata (s)", "Propulsiva (s)", "Potenza (W)",
        "Perdita", "Ecc. durata (s)", "Ecc. V media", "Ecc. V picco", "Ecc./Conc.",
    ];

    public static byte[] Crea(DatiSessione dati, double r2Minimo)
    {
        Licenza.Imposta();
        return Document.Create(documento =>
        {
            documento.Page(pagina =>
            {
                StilePdf.Pagina(pagina, PageSizes.A4.Landscape());
                pagina.Header().Element(c => Intestazione(c, dati.Sessione));
                pagina.Content().PaddingVertical(8).Column(colonna =>
                {
                    colonna.Spacing(12);
                    colonna.Item().Text("In breve").Style(StilePdf.Titolo);
                    if (dati.Serie.Count == 0) colonna.Item().Text("Nessuna serie in questa sessione.");
                    else colonna.Item().Element(c => Riassunto(c, dati));
                    foreach (var serie in dati.Serie) colonna.Item().EnsureSpace(220).Element(c => Serie(c, serie));
                    colonna.Item().EnsureSpace(130).Element(c => StilePdf.Glossario(c, Termini));
                });
                StilePdf.PiePagina(pagina);
            });
            // in fondo, in verticale, la sezione di ogni profilo creato da questa sessione (§14)
            foreach (var profilo in dati.Profili)
            {
                documento.Page(pagina =>
                {
                    StilePdf.Pagina(pagina, PageSizes.A4);
                    pagina.Header().Text($"Profilo creato da questa sessione · {dati.Sessione.NomeAtleta}").FontSize(14).SemiBold();
                    pagina.Content().PaddingVertical(8).Column(colonna =>
                    {
                        colonna.Spacing(10);
                        colonna.Item().Element(c => SezioneProfilo.Componi(c, profilo, r2Minimo));
                        colonna.Item().EnsureSpace(130).Element(c => StilePdf.Glossario(c, SezioneProfilo.Termini));
                    });
                    StilePdf.PiePagina(pagina);
                });
            }
        }).GeneratePdf();
    }

    public static void Salva(DatiSessione dati, double r2Minimo, string percorso) =>
        File.WriteAllBytes(percorso, Crea(dati, r2Minimo));

    private static void Intestazione(IContainer contenitore, RiepilogoSessione s) => contenitore.Column(c =>
    {
        c.Item().Text($"Sessione di {s.NomeAtleta}").FontSize(20).SemiBold();
        string tipo = s.Tipo == TipoSessione.Profilo ? "sessione di profilo" : "allenamento";
        c.Item().Text($"{DataOra(s.DataOra)} · {tipo} · massa corporea {Kg(s.MassaCorporeaKg)} · {s.Esercizi}").FontSize(11);
        if (!string.IsNullOrWhiteSpace(s.Note)) c.Item().Text($"Note: {s.Note}").Italic();
        if (s.Importata) c.Item().Text("Sessione importata dal vecchio ErgoSpeed.").FontColor(Colors.Grey.Darken1);
    });

    private static void Riassunto(IContainer contenitore, DatiSessione dati) => contenitore.Column(c =>
    {
        c.Spacing(6);
        foreach (var gruppo in dati.Serie.GroupBy(s => s.Esercizio))
        {
            var migliore = gruppo.Where(s => double.IsFinite(s.Migliore)).MaxBy(s => s.Migliore);
            c.Item().Text(t =>
            {
                t.DefaultTextStyle(x => x.FontSize(13));
                t.Span($"{gruppo.Key}: ").SemiBold();
                t.Span(migliore is null
                    ? "nessuna velocità registrata"
                    : $"migliore {Num(migliore.Migliore, "0.00")} m/s ({Metrica(migliore)}) a {Kg(migliore.Serie.CaricoKg)}");
            });
        }
        c.Item().Element(x => StilePdf.Tabella(x,
            ["Serie", "Esercizio", "Carico", "Rip. valide", "Migliore", "Perdita finale", "Discesa media"],
            dati.Serie.Select(s => ((IReadOnlyList<string>)
            [
                s.Serie.Ordine.ToString(Italiano), s.Esercizio, Kg(s.Serie.CaricoKg), s.RipetizioniValide.ToString(Italiano),
                double.IsFinite(s.Migliore) ? $"{Num(s.Migliore, "0.00")} m/s {Metrica(s)}" : "–",
                Percento(s.PerditaFinale), double.IsFinite(s.DiscesaMedia) ? $"{Num(s.DiscesaMedia, "0.00")} m/s" : "–",
            ], false))));
    });

    private static void Serie(IContainer contenitore, SerieReport s) => contenitore.Column(c =>
    {
        c.Spacing(4);
        string stato = s.Serie.Stato == StatoSerie.Interrotta ? " · interrotta" : "";
        c.Item().Text($"Serie {s.Serie.Ordine} · {s.Esercizio} · {Kg(s.Serie.CaricoKg)}{stato}").Style(StilePdf.Sottotitolo);
        if (s.Serie.Origine == OrigineSerie.ImportataRiepilogo)
            c.Item().Text("Misure del vecchio programma, importate da un riepilogo.").FontColor(Colors.Grey.Darken1);
        if (s.Serie.Ripetizioni.Count == 0)
        {
            c.Item().Text("Nessuna ripetizione.");
            return;
        }
        c.Item().Height(150).Image(GraficiReport.Ripetizioni(s)).FitArea();
        c.Item().Element(x => StilePdf.Tabella(x, ColonneRipetizioni, s.Serie.Ripetizioni.Select(r => (Valori(r), r.Esclusa))));
    });

    private static IReadOnlyList<string> Valori(RipetizioneArchiviata r)
    {
        var m = r.Misure;
        var e = m.Eccentrica;
        return
        [
            m.Numero.ToString(Italiano) + (r.Esclusa ? " (esclusa)" : ""),
            Num(m.Propulsiva.MpvMs, "0.00"), Num(m.Concentrica.VelocitaMediaMs, "0.00"), Num(m.Concentrica.VelocitaPiccoMs, "0.00"),
            Num(m.Concentrica.AmpiezzaMm, "0"), Num(m.Concentrica.DurataS, "0.00"), Num(m.Propulsiva.DurataPropulsivaS, "0.00"),
            Num(m.Propulsiva.PotenzaMediaW, "0"),
            r.Esclusa ? "–" : Percento(r.Perdita is { } p ? Math.Max(0, p) : double.NaN),
            Num(e?.DurataS ?? double.NaN, "0.00"), Num(e?.VelocitaMediaMs ?? double.NaN, "0.00"),
            Num(e?.VelocitaPiccoMs ?? double.NaN, "0.00"), Num(MisureEccentriche.RapportoTempi(m), "0.0"),
        ];
    }

    private static string Metrica(SerieReport s) => s.Serie.Metrica == MetricaPrincipale.Mpv ? "MPV" : "V media";

    private static string Percento(double frazione) => double.IsFinite(frazione) ? $"{Num(frazione * 100, "0")}%" : "–";
}
