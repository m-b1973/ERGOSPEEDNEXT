namespace ErgoSpeed.Tests.Supporto;

public static class Percorsi
{
    public static string Dati(string nome) => Path.Combine(AppContext.BaseDirectory, "Dati", nome);

    /// <summary>Cartella principale del repository (quella con ErgoSpeed.slnx), per i test che leggono file del progetto.</summary>
    public static string Radice { get; } = TrovaRadice();

    private static string TrovaRadice()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "ErgoSpeed.slnx"))) return d.FullName;
        throw new DirectoryNotFoundException("ErgoSpeed.slnx non trovato sopra " + AppContext.BaseDirectory);
    }
}
