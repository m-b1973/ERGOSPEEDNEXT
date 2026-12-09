using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;

namespace ErgoSpeed.Live;

/// <summary>AvvisoForzaVelocita: perché manca il profilo forza-velocità (null se c'è).</summary>
public sealed record EsitoProfilo(ProfiloSalvato Profilo, string? AvvisoForzaVelocita);

/// <summary>
/// Profili carico-velocità e forza-velocità da una sessione salvata (§10, §11, "calcolo comune"): punti dalle ripetizioni
/// non escluse delle serie dell'esercizio; la ripetizione migliore per carico la sceglie CalcoloProfili.
/// </summary>
public sealed class CreazioneProfilo(Archivio archivio)
{
    public EsitoProfilo Crea(long sessioneId, Esercizio esercizio, MetricaPrincipale metrica)
    {
        var sessione = archivio.LeggiSessione(sessioneId);
        // un profilo per sessione ed esercizio: per rifarlo (ad esempio dopo aver aggiunto serie) si elimina il vecchio
        if (archivio.Profili(sessione.AtletaId, esercizio.Id).Any(p => p.SessioneId == sessioneId))
            throw new ArgumentException("da questa sessione è già stato creato il profilo di " + esercizio.Nome +
                                        ". Per rifarlo elimina prima quello vecchio.");
        var puntiCv = new List<PuntoCaricoVelocita>();
        var puntiFv = new List<PuntoForzaVelocita>();
        foreach (var riepilogo in archivio.SerieDellaSessione(sessioneId).Where(s => s.EsercizioId == esercizio.Id))
        {
            var serie = archivio.LeggiSerie(riepilogo.Id);
            foreach (var misure in serie.Ripetizioni.Where(r => !r.Esclusa).Select(r => r.Misure))
            {
                double valore = misure.Valore(metrica);
                if (double.IsFinite(valore)) puntiCv.Add(new PuntoCaricoVelocita(serie.CaricoKg, valore));
                var p = misure.Propulsiva;
                if (double.IsFinite(p.MpvMs) && double.IsFinite(p.ForzaMediaN))
                    puntiFv.Add(new PuntoForzaVelocita(serie.CaricoKg, p.ForzaMediaN, p.MpvMs));
            }
        }

        // serie importate da un riepilogo: i carichi ci sono ma la metrica scelta manca (MPV non registrata)
        int carichiSerie = archivio.SerieDellaSessione(sessioneId).Where(s => s.EsercizioId == esercizio.Id)
            .Select(s => Math.Round(s.CaricoKg, 2)).Distinct().Count();
        int carichiConValore = puntiCv.Select(p => Math.Round(p.CaricoKg, 2)).Distinct().Count();
        if (metrica == MetricaPrincipale.Mpv && carichiSerie >= CalcoloProfili.CarichiMinimi
            && carichiConValore < CalcoloProfili.CarichiMinimi)
            throw new ArgumentException("le serie di questa sessione non hanno l'MPV (ad esempio perché importate da un " +
                                        "riepilogo). Per creare il profilo scegli «velocità media» come metrica principale " +
                                        "nelle Impostazioni.");

        // ArgumentException con il motivo (meno di 3 carichi, retta che non scende, 1RM non valido): niente salvato
        var caricoVelocita = CalcoloProfili.CaricoVelocita(puntiCv, esercizio.MvtMs, metrica);
        ProfiloForzaVelocita? forzaVelocita = null;
        string? avviso = null;
        try
        {
            forzaVelocita = CalcoloProfili.ForzaVelocita(puntiFv, sessione.MassaCorporeaKg);
        }
        catch (ArgumentException e)
        {
            avviso = $"Profilo forza-velocità non calcolato: {e.Message}";
        }

        long id = archivio.SalvaProfilo(sessione.AtletaId, esercizio.Id, sessione.DataOra, sessioneId, caricoVelocita,
            forzaVelocita);
        return new EsitoProfilo(archivio.Profili(sessione.AtletaId, esercizio.Id).Single(p => p.Id == id), avviso);
    }
}
