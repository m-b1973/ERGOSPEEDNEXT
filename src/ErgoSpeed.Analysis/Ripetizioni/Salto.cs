using ErgoSpeed.Analysis.Segnale;

namespace ErgoSpeed.Analysis.Ripetizioni;

/// <summary>Nei salti la salita (concentrica) finisce allo stacco: in volo non si spinge più.</summary>
public static class Salto
{
    /// <summary>
    /// Oltre questa altezza sulla posizione iniziale è un salto. Nelle prove gli squat veloci finiti sulle punte arrivano a
    /// 107 mm, i salti più bassi partono da circa 140.
    /// </summary>
    public const double AltezzaMinimaMm = 120;

    /// <summary>Velocità minima allo stacco (circa 5 cm di volo): nelle prove i salti partono da 1,65 m/s.</summary>
    public const double VelocitaMinimaStaccoMs = 1.0;

    /// <summary>La ripetizione finisce in volo: chi scende da lì atterra. Vale anche prima di accorciare la salita allo stacco.</summary>
    public static bool FinisceInVolo(Ripetizione r) =>
        r.ConcentricoOltreInizialeMm >= AltezzaMinimaMm && r.Concentrica.VelocitaPiccoMs >= VelocitaMinimaStaccoMs;

    /// <summary>
    /// Se la ripetizione è un salto, la stessa con la salita accorciata allo stacco, cioè alla fine della fase propulsiva:
    /// con a = −g la forza a terra è zero. Altrimenti, o senza lo spostamento oltre la posizione iniziale, quella ricevuta.
    /// Applicarla di nuovo non cambia niente.
    /// </summary>
    public static Ripetizione FinoAlloStacco(SegnaleFiltrato s, Ripetizione r, ParametriRilevamento p, double massaSistemaKg)
    {
        if (!(r.ConcentricoOltreInizialeMm >= AltezzaMinimaMm) || !double.IsFinite(r.Concentrica.InizioS)
            || !double.IsFinite(r.Concentrica.DurataS)) return r;
        int inizio = (int)Math.Round((r.Concentrica.InizioS - s.T0) * s.Fs);
        int fine = inizio + (int)Math.Round(r.Concentrica.DurataS * s.Fs);
        if (inizio < 0 || fine >= s.Lunghezza || fine <= inizio) return r;

        var intera = CalcoloMisure.MisuraPropulsiva(s, new Fase(VersoFase.Concentrica, inizio, fine), p, massaSistemaKg);
        int stacco = inizio + (int)Math.Round(intera.DurataPropulsivaS * s.Fs);
        if (stacco >= fine || Math.Abs(s.VelocitaMs[stacco]) < VelocitaMinimaStaccoMs) return r;

        var spinta = new Fase(VersoFase.Concentrica, inizio, stacco);
        return r with
        {
            Concentrica = CalcoloMisure.MisuraFase(s, spinta, p),
            Propulsiva = CalcoloMisure.MisuraPropulsiva(s, spinta, p, massaSistemaKg),
            DinamicaConcentrica = CalcoloDinamica.Misura(s, spinta, p, massaSistemaKg),
        };
    }
}
