using ClosedXML.Excel;

namespace ErgoSpeed.Reports;

/// <summary>Excel di una sessione o di un periodo (§14): fogli "Ripetizioni" e "Profili".</summary>
public static class EsportazioneExcel
{
    public static void Salva(IReadOnlyList<DatiSessione> sessioni, IReadOnlyList<RigaProfiloReport> profili, string percorso)
    {
        using var cartella = new XLWorkbook();
        Foglio(cartella, "Ripetizioni", ColonneReport.Ripetizioni, ColonneReport.Righe(sessioni));
        Foglio(cartella, "Profili", ColonneReport.Profili, profili);
        cartella.SaveAs(percorso);
    }

    private static void Foglio<T>(XLWorkbook cartella, string nome, IReadOnlyList<Colonna<T>> colonne, IEnumerable<T> righe)
    {
        var foglio = cartella.Worksheets.Add(nome);
        for (int c = 0; c < colonne.Count; c++) foglio.Cell(1, c + 1).Value = colonne[c].Intestazione;
        foglio.Row(1).Style.Font.Bold = true;
        int r = 2;
        foreach (var riga in righe)
        {
            for (int c = 0; c < colonne.Count; c++) Scrivi(foglio.Cell(r, c + 1), colonne[c].Valore(riga));
            r++;
        }
        foglio.SheetView.FreezeRows(1);
        foglio.Columns(1, colonne.Count).AdjustToContents();
    }

    private static void Scrivi(IXLCell cella, object valore)
    {
        switch (valore)
        {
            case double d when double.IsFinite(d):
                cella.Value = d;
                break;
            case DateTime t:
                cella.Value = t;
                cella.Style.DateFormat.Format = "dd/mm/yyyy hh:mm";
                break;
            case string s:
                cella.Value = s;
                break;
        }
    }
}
