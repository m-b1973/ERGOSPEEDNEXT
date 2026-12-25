using System.Reflection;
using ErgoSpeed.Data;

namespace ErgoSpeed.Tests;

public sealed class VersioneTest
{
    private static readonly Assembly Programma = typeof(Archivio).Assembly;

    [Fact]
    public void Versione_1_0_28() => Assert.Equal(new Version(1, 0, 28, 0), Programma.GetName().Version);

    [Fact]
    public void Editore_Spinitalia() =>
        Assert.Equal("Spinitalia", Programma.GetCustomAttribute<AssemblyCompanyAttribute>()?.Company);

    [Fact]
    public void Prodotto_ErgoSpeedNext() =>
        Assert.Equal("ErgoSpeed Next", Programma.GetCustomAttribute<AssemblyProductAttribute>()?.Product);

    [Fact]
    public void VersioneInformativa_SenzaCodiceDelCommit() =>
        Assert.Equal("1.0.28", Programma.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
}
