using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;

namespace ErgoSpeed.Tests.Supporto;

/// <summary>Ripetizioni, serie e profili di prova per i test dei report.</summary>
public static class DatiReportProva
{
    /// <summary>
    /// Ripetizione con MPV e velocità media date, forza F = 2000 − 1000·MPV e una discesa di 0,8 s alla velocità
    /// discesaMs (null = senza fase eccentrica). La salita dura 0,5 s, quindi Ecc./Conc. = 1,6.
    /// </summary>
    public static Ripetizione Rip(int numero, double mpv, double vMedia, double? discesaMs = 0.6) =>
        new(numero,
            new MisureFase(VersoFase.Concentrica, 0, 500, 0.5, vMedia, vMedia * 1.8, 0.2, 300),
            new MisurePropulsive(0.4, 0.8, mpv, 2000 - 1000 * mpv, (2000 - 1000 * mpv) * mpv, 2000),
            discesaMs is { } v ? new MisureFase(VersoFase.Eccentrica, 1, 500, 0.8, v, v * 1.5, 0.3, 200) : null);

    /// <summary>Ripetizione importata da un riepilogo: niente MPV né forza, niente discesa.</summary>
    public static Ripetizione RipDaRiepilogo(int numero, double vMedia) =>
        new(numero,
            new MisureFase(VersoFase.Concentrica, 0, 600, 0.6, vMedia, vMedia * 1.8, 0.2, 300),
            new MisurePropulsive(double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN),
            null);

    public static long Serie(Archivio archivio, long sessione, long esercizio, double carico,
        params (Ripetizione Rip, bool Esclusa, double? Perdita)[] ripetizioni) =>
        archivio.SalvaSerie(new SerieDaSalvare(sessione, esercizio, carico, StatoSerie.Completa, "serie", 0.1,
            MetricaPrincipale.Mpv, [new Campione(0, 0), new Campione(0.5, 250)],
            ripetizioni.Select(r => new RipetizioneArchiviata(r.Rip, r.Esclusa, r.Perdita)).ToList()));

    /// <summary>
    /// Profilo da tre carichi con v = 1,3 + spostamento − 0,005·carico (1RM 200 kg senza spostamento, 220 kg con 0,1)
    /// e F = 2000 − 1000·v: F0 2000 N, V0 2 m/s, Pmax 1000 W, carico ottimale 60 kg.
    /// </summary>
    public static long Profilo(Archivio archivio, long atleta, long esercizio, DateTime data, double spostamento = 0,
        long? sessione = null)
    {
        double[] carichi = [60, 100, 140];
        var cv = CalcoloProfili.CaricoVelocita(
            carichi.Select(c => new PuntoCaricoVelocita(c, 1.3 + spostamento - 0.005 * c)), 0.30, MetricaPrincipale.Mpv);
        var fv = CalcoloProfili.ForzaVelocita(
            carichi.Select(c => 1.3 - 0.005 * c).Zip(carichi, (v, c) => new PuntoForzaVelocita(c, 2000 - 1000 * v, v)), 80);
        return archivio.SalvaProfilo(atleta, esercizio, data, sessione, cv, fv);
    }
}
