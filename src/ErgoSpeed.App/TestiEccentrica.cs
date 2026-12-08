using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.App;

/// <summary>Misure della fase eccentrica come testo; "–" quando la fase manca (§8).</summary>
public static class TestiEccentrica
{
    public static string Durata(Ripetizione r) => Formato.Num(r.Eccentrica?.DurataS ?? double.NaN, "0.00");
    public static string VelocitaMedia(Ripetizione r) => Formato.Num(r.Eccentrica?.VelocitaMediaMs ?? double.NaN, "0.00");
    public static string VelocitaPicco(Ripetizione r) => Formato.Num(r.Eccentrica?.VelocitaPiccoMs ?? double.NaN, "0.00");
    public static string Rapporto(Ripetizione r) => Formato.Num(MisureEccentriche.RapportoTempi(r), "0.0");

    /// <summary>Riga sotto il numero grande dell'allenamento dal vivo.</summary>
    public static string Discesa(Ripetizione r) => r.Eccentrica is { } e
        ? $"Discesa {Formato.Num(e.DurataS, "0.00")} s · {Formato.Num(e.VelocitaMediaMs, "0.00")} m/s"
        : "Discesa –";
}
