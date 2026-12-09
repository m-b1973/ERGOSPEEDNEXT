using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

/// <summary>Le scelte dell'installer che non si possono provare senza installare: le fissa il testo dello script.</summary>
public sealed class InstallerTest
{
    private static readonly string Script =
        File.ReadAllText(Path.Combine(Percorsi.Radice, "installer", "ErgoSpeedNext.iss"));

    [Theory]
    [InlineData("PrivilegesRequired=lowest")]
    [InlineData("ArchitecturesAllowed=x64compatible")]
    [InlineData("ArchitecturesInstallIn64BitMode=x64compatible")]
    [InlineData("MinVersion=10.0")]
    [InlineData("AppPublisher=Spinitalia")]
    [InlineData("CloseApplications=yes")]
    [InlineData("AppId={{7E3B9C21-5D4A-4F6B-9A2E-1C8D0F3B6A55}")]
    public void Script_ContieneLaScelta(string riga) =>
        Assert.Contains(riga, Script.Split('\n').Select(l => l.Trim()));

    [Fact]
    public void Disinstallazione_NonToccaLArchivio()
    {
        Assert.DoesNotContain("localappdata", Script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("[UninstallDelete]", Script, StringComparison.OrdinalIgnoreCase);
    }
}
