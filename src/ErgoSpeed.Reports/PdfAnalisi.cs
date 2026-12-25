using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ScottPlot;
using Color = ScottPlot.Color;
using Colors = QuestPDF.Helpers.Colors;

namespace ErgoSpeed.Reports;

/// <summary>Una curva dell'analisi: X è il tempo mostrato, dall'inizio della ripetizione. La seconda ripetizione è tratteggiata.</summary>
public sealed record CurvaAnalisi(string Nome, string Colore, double[] X, double[] Y, float Spessore, bool Tratteggiata);

/// <summary>Un punto chiave segnato sui grafici; la seconda ripetizione, se c'è, ha solo il pallino.</summary>
public sealed record PuntoAnalisi(int Numero, double X, double PosizioneMm, double VelocitaMs,
    (double X, double PosizioneMm, double VelocitaMs)? Seconda);

public sealed record TabellaAnalisi(IReadOnlyList<string> Intestazioni, IReadOnlyList<IReadOnlyList<string>> Righe);

/// <summary>Quello che si vede nella finestra «Analisi della ripetizione»: curve accese, tratto di tempo inquadrato, punti e misure scelti.</summary>
public sealed record DatiAnalisi(string Titolo, string Ripetizioni, IReadOnlyList<CurvaAnalisi> Velocita, IReadOnlyList<CurvaAnalisi> Posizione,
    double Da, double A, double? PosizioneInizialeMm, IReadOnlyList<PuntoAnalisi> Punti, TabellaAnalisi TabellaPunti,
    TabellaAnalisi TabellaMisure, string Nota);

/// <summary>L'analisi di una ripetizione su carta: gli stessi grafici della finestra, a sfondo chiaro, e le tabelle.</summary>
public static class PdfAnalisi
{
    private static readonly Color Scuro = Color.FromHex("#202124");
    private static readonly Color Tenue = Color.FromHex("#5F6368");

    public static byte[] Crea(DatiAnalisi d)
    {
        Licenza.Imposta();
        return Document.Create(documento => documento.Page(pagina =>
        {
            StilePdf.Pagina(pagina, PageSizes.A4);
            pagina.Header().Column(c =>
            {
                c.Item().Text("Analisi della ripetizione").FontSize(20).SemiBold();
                c.Item().Text(d.Titolo).FontSize(11);
                c.Item().Text(d.Ripetizioni).FontSize(11).SemiBold();
            });
            pagina.Content().PaddingVertical(8).Column(colonna =>
            {
                colonna.Spacing(8);
                colonna.Item().Inlined(l =>
                {
                    l.HorizontalSpacing(16);
                    l.VerticalSpacing(3);
                    foreach (var curva in d.Velocita)
                        l.Item().Row(r =>
                        {
                            r.AutoItem().AlignMiddle().Width(26).Height(6).Svg(Tratto(curva));
                            r.AutoItem().PaddingLeft(5).Text(curva.Nome);
                        });
                });
                colonna.Item().Image(Grafico(d, posizione: false)).FitWidth();
                colonna.Item().Image(Grafico(d, posizione: true)).FitWidth();
                // affiancate una ripetizione sta in un foglio; nel confronto le misure sono troppe e vanno una sotto l'altra
                bool affiancate = d.Posizione.Count == 1 && d.TabellaPunti.Righe.Count > 0 && d.TabellaMisure.Righe.Count > 0;
                if (affiancate)
                    colonna.Item().Row(r =>
                    {
                        r.Spacing(14);
                        r.RelativeItem(9).Element(x => Sezione(x, "Punti sul grafico", d.TabellaPunti, primaStretta: true, 40));
                        r.RelativeItem(11).Element(x => Sezione(x, "Misure", d.TabellaMisure, primaStretta: false, 40));
                    });
                else
                {
                    if (d.TabellaPunti.Righe.Count > 0)
                        colonna.Item().EnsureSpace(80).Element(x => Sezione(x, "Punti sul grafico", d.TabellaPunti, primaStretta: true, 62));
                    if (d.TabellaMisure.Righe.Count > 0)
                        colonna.Item().EnsureSpace(80).Element(x => Sezione(x, "Misure", d.TabellaMisure, primaStretta: false, 62));
                }
                colonna.Item().Text(d.Nota).FontSize(8.5f).FontColor(Colors.Grey.Darken1);
            });
            StilePdf.PiePagina(pagina);
        })).GeneratePdf();
    }

    public static void Salva(DatiAnalisi dati, string percorso) => File.WriteAllBytes(percorso, Crea(dati));

    private static string Tratto(CurvaAnalisi c) =>
        $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 26 6\"><line x1=\"0\" y1=\"3\" x2=\"26\" y2=\"3\" stroke=\"{c.Colore}\" " +
        $"stroke-width=\"3\"{(c.Tratteggiata ? " stroke-dasharray=\"6 4\"" : "")}/></svg>";

    private static void Sezione(IContainer contenitore, string titolo, TabellaAnalisi tabella, bool primaStretta, float numeri) =>
        contenitore.Column(c =>
        {
            c.Item().PaddingBottom(3).Text(titolo).Style(StilePdf.Sottotitolo);
            c.Item().Element(x => Tabella(x, tabella, primaStretta, numeri));
        });

    /// <summary>Numeri a destra; i nomi hanno la colonna larga.</summary>
    private static void Tabella(IContainer contenitore, TabellaAnalisi tabella, bool primaStretta, float numeri)
    {
        int nomi = primaStretta ? 1 : 0;
        contenitore.Table(t =>
        {
            t.ColumnsDefinition(c =>
            {
                for (int i = 0; i < tabella.Intestazioni.Count; i++)
                    if (i == nomi) c.RelativeColumn();
                    else c.ConstantColumn(i < nomi ? 24 : numeri);
            });
            t.Header(h =>
            {
                for (int i = 0; i < tabella.Intestazioni.Count; i++)
                    Allinea(h.Cell().Element(StilePdf.CellaIntestazione), i > nomi).Text(tabella.Intestazioni[i]).SemiBold();
            });
            foreach (var riga in tabella.Righe)
                for (int i = 0; i < riga.Count; i++)
                    Allinea(t.Cell().Element(StilePdf.Cella), i > nomi).Text(riga[i]);
        });
        static IContainer Allinea(IContainer c, bool destra) => destra ? c.AlignRight() : c;
    }

    private static byte[] Grafico(DatiAnalisi d, bool posizione)
    {
        var plot = new Plot { ScaleFactor = 1.6 };
        plot.YLabel(posizione ? "Posizione (mm)" : "Velocità (m/s)");
        if (posizione) plot.XLabel("Tempo (s)");
        plot.Axes.Left.Label.FontSize = plot.Axes.Bottom.Label.FontSize = 15;
        plot.Axes.Left.TickLabelStyle.FontSize = plot.Axes.Bottom.TickLabelStyle.FontSize = 13;
        // stessi margini: un istante sta alla stessa altezza della pagina nei due grafici
        plot.Axes.Left.MinimumSize = plot.Axes.Left.MaximumSize = 84;
        plot.Axes.Right.MinimumSize = plot.Axes.Right.MaximumSize = 14;

        double min = double.MaxValue, max = double.MinValue;
        void Comprendi(double y) => (min, max) = (Math.Min(min, y), Math.Max(max, y));
        if (!posizione)
        {
            var zero = plot.Add.HorizontalLine(0);
            zero.Color = Tenue.WithAlpha(120);
            zero.LineWidth = 1;
        }
        // l'ultima disegnata sta sopra: è la prima dell'elenco, il 10 Hz della ripetizione scelta
        foreach (var c in (posizione ? d.Posizione : d.Velocita).Reverse())
        {
            var (x, y) = Inquadrata(c, d.Da, d.A);
            if (x.Length < 2) continue;
            var linea = plot.Add.SignalXY(x, y);
            linea.MarkerSize = 0;
            linea.LineWidth = c.Spessore;
            linea.Color = Color.FromHex(c.Colore);
            if (c.Tratteggiata) linea.LinePattern = LinePattern.Dashed;
            Comprendi(y.Min());
            Comprendi(y.Max());
        }
        if (posizione && d.PosizioneInizialeMm is { } iniziale)
        {
            var linea = plot.Add.HorizontalLine(iniziale);
            linea.Color = Tenue;
            linea.LineWidth = 1.5f;
            linea.LinePattern = LinePattern.Dashed;
        }
        if (min > max) (min, max) = (0, 1);
        double ampiezza = Math.Max(max - min, posizione ? 5 : 0.05);
        const double riga = 0.065; // altezza di un numero, in parte del grafico
        double sotto = min - ampiezza * 0.07;
        double sopra = posizione ? max + ampiezza * 0.08 : max + ampiezza * 1.07 * riga * 3.6 / (1 - riga * 3.6);

        void Pallino(double x, double y, Color colore)
        {
            if (x < d.Da || x > d.A) return;
            var m = plot.Add.Marker(x, y);
            m.MarkerSize = 8;
            m.Color = colore;
        }
        foreach (var p in d.Punti)
        {
            if (p.Seconda is { } s) Pallino(s.X, posizione ? s.PosizioneMm : s.VelocitaMs, Color.FromHex(d.Posizione[^1].Colore));
            if (p.X < d.Da || p.X > d.A) continue;
            var linea = plot.Add.VerticalLine(p.X);
            linea.Color = Tenue.WithAlpha(170);
            linea.LineWidth = 1;
            linea.LinePattern = LinePattern.Dotted;
            Pallino(p.X, posizione ? p.PosizioneMm : p.VelocitaMs, Scuro);
            if (posizione) continue;
            // su tre righe a rotazione: in fondo allo squat tre punti distano pochi millesimi
            var numero = plot.Add.Text(p.Numero.ToString(), p.X, sopra - (sopra - sotto) * riga * (0.15 + 1.1 * ((p.Numero - 1) % 3)));
            numero.LabelFontSize = 13;
            numero.LabelBold = true;
            numero.LabelFontColor = ScottPlot.Colors.White;
            numero.LabelBackgroundColor = Scuro;
            numero.LabelPadding = 2;
            numero.LabelAlignment = Alignment.UpperCenter;
        }
        plot.Axes.SetLimits(d.Da, d.A, sotto, sopra);
        return plot.GetImageBytes(1600, posizione ? 400 : 600, ScottPlot.ImageFormat.Png);
    }

    /// <summary>Solo la parte inquadrata, con un valore in più per lato: la linea arriva fino ai bordi.</summary>
    public static (double[] X, double[] Y) Inquadrata(CurvaAnalisi c, double da, double a)
    {
        int primo = Array.FindIndex(c.X, x => x >= da), ultimo = Array.FindLastIndex(c.X, x => x <= a);
        if (primo < 0 || ultimo < primo) return ([], []);
        primo = Math.Max(0, primo - 1);
        ultimo = Math.Min(c.X.Length - 1, ultimo + 1);
        return (c.X[primo..(ultimo + 1)], c.Y[primo..(ultimo + 1)]);
    }
}
