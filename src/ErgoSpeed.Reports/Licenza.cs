using QuestPDF.Infrastructure;

namespace ErgoSpeed.Reports;

internal static class Licenza
{
    /// <summary>QuestPDF Community: gratuita per uso personale (decisione del 9 dicembre 2026, §14).</summary>
    internal static void Imposta() => QuestPDF.Settings.License = LicenseType.Community;
}
