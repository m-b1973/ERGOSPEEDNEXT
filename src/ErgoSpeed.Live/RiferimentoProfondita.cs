using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Live;

/// <summary>Da dove viene il riferimento: scritto prima, prima ripetizione di una serie già fatta nella seduta, o di questa.</summary>
public enum OrigineRiferimento { Obiettivo, Seduta, Serie }

public enum StatoProfondita { NonRaggiunta, Raggiunta, Oltre }

/// <summary>
/// Profondità (mm) a cui si confrontano le ripetizioni della serie. Negli esercizi che iniziano in salita è la strada della
/// salita. Non decide che cosa conta: per quello c'è lo spostamento minimo dell'esercizio.
/// </summary>
public sealed record RiferimentoProfondita(double Mm, OrigineRiferimento Origine)
{
    /// <summary>La misura da confrontare con il riferimento; NaN se la ripetizione non ce l'ha.</summary>
    public static double Misura(Ripetizione r, bool iniziaConEccentrica) =>
        iniziaConEccentrica ? r.EccentricoDaInizialeMm : r.Concentrica.AmpiezzaMm;

    public StatoProfondita Stato(double mm, double tolleranzaMm) =>
        mm < Mm - tolleranzaMm ? StatoProfondita.NonRaggiunta : mm > Mm + tolleranzaMm ? StatoProfondita.Oltre : StatoProfondita.Raggiunta;
}
