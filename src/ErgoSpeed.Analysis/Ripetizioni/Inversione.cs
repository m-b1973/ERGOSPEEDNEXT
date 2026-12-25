using ErgoSpeed.Analysis.Segnale;

namespace ErgoSpeed.Analysis.Ripetizioni;

/// <summary>
/// L'inversione è l'ultimo istante, prima della salita, in cui il carico smette di scendere. Serve solo al tempo al picco di
/// velocità: MPV e medie partono dalla soglia di velocità, perché una sosta in fondo le abbasserebbe anche della metà.
/// </summary>
public static class Inversione
{
    /// <summary>
    /// Secondi tra l'inversione e l'inizio della salita. 0 se la salita non viene dopo una discesa (stacco, trazioni) o se le
    /// fasi non sono nel segnale (serie importate da riepilogo).
    /// </summary>
    public static double AnticipoS(SegnaleFiltrato s, Ripetizione r, bool concentricaVersoAlto)
    {
        if (r.Eccentrica is not { } discesa || !double.IsFinite(discesa.InizioS) || !double.IsFinite(discesa.DurataS)
            || !double.IsFinite(r.Concentrica.InizioS)) return 0;
        int fineDiscesa = (int)Math.Round((discesa.InizioS + discesa.DurataS - s.T0) * s.Fs);
        int inizio = (int)Math.Round((r.Concentrica.InizioS - s.T0) * s.Fs);
        if (fineDiscesa < 0 || inizio >= s.Lunghezza || fineDiscesa >= inizio) return 0;

        double verso = concentricaVersoAlto ? 1 : -1;
        int i = inizio;
        while (i > fineDiscesa && s.VelocitaMs[i - 1] * verso > 0) i--;
        return (inizio - i) / s.Fs;
    }
}
