namespace ErgoSpeed.Tests.Supporto;

public static class Percorsi
{
    public static string Dati(string nome) => Path.Combine(AppContext.BaseDirectory, "Dati", nome);
}
