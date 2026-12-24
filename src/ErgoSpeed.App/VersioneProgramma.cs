using System.Reflection;

namespace ErgoSpeed.App;

/// <summary>Il numero di versione del programma (da Directory.Build.props), per mostrarlo nell'interfaccia.</summary>
public static class VersioneProgramma
{
    public static string Numero { get; } =
        typeof(VersioneProgramma).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            .Split('+')[0]
        ?? typeof(VersioneProgramma).Assembly.GetName().Version?.ToString(3)
        ?? "";

    /// <summary>Testo sotto il nome nel menu: «versione 1.0.25».</summary>
    public static string Testo => Numero.Length > 0 ? $"versione {Numero}" : "";
}
