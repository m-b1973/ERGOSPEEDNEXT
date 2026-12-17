using System.Text.RegularExpressions;
using ErgoSpeed.Analysis.Metriche;

namespace ErgoSpeed.Tests;

/// <summary>Le colonne delle tabelle delle ripetizioni nelle schermate usano i nomi dell'elenco unico (e della Guida).</summary>
public sealed class IntestazioniViewTest
{
    private static string Vista(string nome)
    {
        var cartella = new DirectoryInfo(AppContext.BaseDirectory);
        while (cartella is not null && !File.Exists(Path.Combine(cartella.FullName, "ErgoSpeed.slnx"))) cartella = cartella.Parent;
        return File.ReadAllText(Path.Combine(cartella!.FullName, "src", "ErgoSpeed.App", "Views", nome));
    }

    [Fact]
    public void TabellaAllenamento_SoloMetricheDellaGuida()
    {
        var xaml = Vista("LiveView.xaml");
        var intestazioni = Regex.Matches(xaml, "DataGridTextColumn Header=\"([^\"]*)\"").Select(m => m.Groups[1].Value)
            .Where(h => h != "N°").ToList();
        var nomi = CatalogoMetriche.Tutte.Select(m => m.Intestazione).ToHashSet();

        Assert.NotEmpty(intestazioni);
        Assert.All(intestazioni, h => Assert.Contains(h, nomi));
        Assert.Equal(intestazioni.Count, intestazioni.Distinct().Count());
        Assert.Contains("Spazio al picco di V (mm)", intestazioni);
    }
}
