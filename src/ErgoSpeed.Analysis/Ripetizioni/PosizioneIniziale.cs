using ErgoSpeed.Analysis.Segnale;

namespace ErgoSpeed.Analysis.Ripetizioni;

/// <summary>
/// Spostamenti rispetto alla posizione iniziale, quella da cui comincia la prima discesa (nello squat, in piedi). A
/// differenza di quelli di fase non cambiano se la discesa parte più in alto, dopo un salto o sulle punte.
/// </summary>
public static class PosizioneIniziale
{
    /// <summary>
    /// Per ogni ripetizione: Discesa, dalla posizione iniziale al punto più basso; Salita, quanto la salita finisce oltre la
    /// posizione iniziale (negativa se si ferma prima), nei salti fino al punto più alto del volo; Totale, dall'inizio della discesa al punto più basso. NaN negli esercizi che iniziano in salita e senza la fase.
    /// </summary>
    public static IReadOnlyList<(double Discesa, double Salita, double Totale)> Misura(SegnaleFiltrato s, IReadOnlyList<Ripetizione> ripetizioni,
        bool concentricaVersoAlto, bool iniziaConEccentrica)
    {
        int? Indice(double tempoS)
        {
            if (!double.IsFinite(tempoS)) return null;
            int i = (int)Math.Round((tempoS - s.T0) * s.Fs);
            return i >= 0 && i < s.Lunghezza ? i : null;
        }
        double? Posizione(double tempoS) => Indice(tempoS) is { } i ? s.PosizioneM[i] * 1000 : null;

        double? iniziale = iniziaConEccentrica && ripetizioni.FirstOrDefault(r => r.Eccentrica is not null)?.Eccentrica is { } prima
            ? Posizione(prima.InizioS) : null;
        double alto = concentricaVersoAlto ? 1 : -1;
        double soglia = new ParametriRilevamento().SogliaVelocitaMs;
        // di quanto il punto più alto sta sopra la posizione iniziale: nei salti la salita è finita allo stacco, ma si sale ancora
        double Oltre(MisureFase f)
        {
            if (iniziale is null || Indice(f.InizioS + f.DurataS) is not { } i) return double.NaN;
            while (i + 1 < s.Lunghezza && s.VelocitaMs[i + 1] * alto >= soglia) i++;
            return (s.PosizioneM[i] * 1000 - iniziale.Value) * alto;
        }
        // punto più basso tra l'inizio della discesa e quello della salita: la fase di discesa si chiude sotto 0,05 m/s, ma
        // chi arriva piano in fondo scende ancora di qualche millimetro
        (double Discesa, double Totale) FinoAlFondo(Ripetizione r)
        {
            if (iniziale is null || r.Eccentrica is null || Indice(r.Eccentrica.InizioS) is not { } inizio
                || Indice(r.Concentrica.InizioS) is not { } fine || fine < inizio) return (double.NaN, double.NaN);
            double fondo = double.MaxValue;
            for (int i = inizio; i <= fine; i++) fondo = Math.Min(fondo, s.PosizioneM[i] * 1000 * alto);
            return (iniziale.Value * alto - fondo, s.PosizioneM[inizio] * 1000 * alto - fondo);
        }
        return ripetizioni.Select(r =>
        {
            var (discesa, totale) = FinoAlFondo(r);
            return (discesa, Oltre(r.Concentrica), totale);
        }).ToList();
    }
}
