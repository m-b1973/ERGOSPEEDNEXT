using System.Globalization;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;

namespace ErgoSpeed.App.ViewModels;

/// <summary>Un profilo salvato in una tabella (scheda atleta, schermata Profili).</summary>
public sealed class RigaProfilo(ProfiloSalvato p, double r2Minimo, IReadOnlyDictionary<long, string> nomiEsercizi)
{
    public ProfiloSalvato Dati => p;
    public string Data => p.Data.ToString("dd/MM/yyyy", CultureInfo.CurrentCulture);
    public string Esercizio => nomiEsercizi.TryGetValue(p.EsercizioId, out var nome) ? nome : "";
    public string Metrica => p.CaricoVelocita.Metrica == MetricaPrincipale.Mpv ? "MPV" : "V media";
    public string UnoRm => Formato.Kg(p.CaricoVelocita.UnoRmKg);
    public string R2 => Formato.Num(p.CaricoVelocita.R2, "0.000") + (p.CaricoVelocita.R2 < r2Minimo ? "  ⚠" : "");
    /// <summary>R² forza-velocità, «–» se il profilo forza-velocità non c'è.</summary>
    public string R2Fv => p.ForzaVelocita is { } f ? Formato.Num(f.R2, "0.000") + (f.R2 < r2Minimo ? "  ⚠" : "") : "–";
    public string F0 => p.ForzaVelocita is { } f ? $"{Formato.Num(f.F0NKg, "0.0")} N/kg" : "–";
    public string V0 => p.ForzaVelocita is { } f ? $"{Formato.Num(f.V0Ms, "0.00")} m/s" : "–";
    public string Pmax => p.ForzaVelocita is { } f ? $"{Formato.Num(f.PmaxWKg, "0.0")} W/kg" : "–";
}
