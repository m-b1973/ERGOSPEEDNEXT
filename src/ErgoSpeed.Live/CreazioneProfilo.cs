using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;

namespace ErgoSpeed.Live;

/// <summary>AvvisoForzaVelocita: perché manca il profilo forza-velocità (null se c'è).</summary>
public sealed record EsitoProfilo(ProfiloSalvato Profilo, string? AvvisoForzaVelocita);

/// <summary>I due profili calcolati, non ancora salvati; AvvisoForzaVelocita come in EsitoProfilo.</summary>
public sealed record ProfiliCalcolati(ProfiloCaricoVelocita CaricoVelocita, ProfiloForzaVelocita? ForzaVelocita,
    string? AvvisoForzaVelocita);

/// <summary>Carico e ripetizioni di una serie dell'esercizio, come entrano nel profilo.</summary>
public sealed record SeriePerProfilo(double CaricoKg, IReadOnlyList<RipetizioneArchiviata> Ripetizioni);

/// <summary>
/// Profili carico-velocità e forza-velocità da una sessione salvata (§10, §11, "calcolo comune"): punti dalle ripetizioni
/// non escluse delle serie dell'esercizio; la ripetizione migliore per carico la sceglie CalcoloProfili.
/// </summary>
public sealed class CreazioneProfilo(Archivio archivio)
{
    /// <summary>Con profondita il profilo usa solo le ripetizioni entro l'intervallo, e lo ricorda (anche nei ricalcoli).</summary>
    public EsitoProfilo Crea(long sessioneId, Esercizio esercizio, MetricaPrincipale metrica,
        IntervalloProfondita? profondita = null)
    {
        var sessione = archivio.LeggiSessione(sessioneId);
        // un profilo per sessione ed esercizio: per rifarlo (ad esempio dopo aver aggiunto serie) si elimina il vecchio
        if (archivio.Profili(sessione.AtletaId, esercizio.Id).Any(p => p.SessioneId == sessioneId))
            throw new ArgumentException("da questa sessione è già stato creato il profilo di " + esercizio.Nome +
                                        ". Per rifarlo elimina prima quello vecchio.");
        var serie = archivio.SerieDellaSessione(sessioneId).Where(s => s.EsercizioId == esercizio.Id)
            .Select(s => archivio.LeggiSerie(s.Id, conCampioni: false))
            .Select(s => new SeriePerProfilo(s.CaricoKg, s.Ripetizioni)).ToList();
        var calcolati = Calcola(serie, esercizio, metrica, sessione.MassaCorporeaKg, profondita);
        long id = archivio.SalvaProfilo(sessione.AtletaId, esercizio.Id, sessione.DataOra, sessioneId,
            calcolati.CaricoVelocita, calcolati.ForzaVelocita, profondita);
        return new EsitoProfilo(archivio.Profili(sessione.AtletaId, esercizio.Id).Single(p => p.Id == id),
            calcolati.AvvisoForzaVelocita);
    }

    /// <summary>
    /// I due profili dalle serie dell'esercizio, senza salvarli (serve anche per ricalcolarli dopo una correzione).
    /// ArgumentException con il motivo se il carico-velocità non è calcolabile (meno di 3 carichi, retta che non scende,
    /// 1RM non valido, MPV mancante). Con profondita contano solo le ripetizioni entro l'intervallo (quelle senza
    /// profondità no).
    /// </summary>
    public static ProfiliCalcolati Calcola(IReadOnlyList<SeriePerProfilo> serie, Esercizio esercizio,
        MetricaPrincipale metrica, double massaCorporeaKg, IntervalloProfondita? profondita = null)
    {
        if (profondita is not null)
            serie = serie.Select(s => s with
            {
                Ripetizioni = s.Ripetizioni.Where(r => profondita.Contiene(r.Misure.EccentricoDaInizialeMm)).ToList(),
            }).Where(s => s.Ripetizioni.Count > 0).ToList();
        var puntiCv = new List<PuntoCaricoVelocita>();
        var puntiFv = new List<PuntoForzaVelocita>();
        foreach (var s in serie)
        {
            foreach (var misure in s.Ripetizioni.Where(r => !r.Esclusa).Select(r => r.Misure))
            {
                double valore = misure.Valore(metrica);
                if (double.IsFinite(valore)) puntiCv.Add(new PuntoCaricoVelocita(s.CaricoKg, valore));
                var p = misure.Propulsiva;
                if (double.IsFinite(p.MpvMs) && double.IsFinite(p.ForzaMediaN))
                    puntiFv.Add(new PuntoForzaVelocita(s.CaricoKg, p.ForzaMediaN, p.MpvMs));
            }
        }

        // serie importate da un riepilogo: i carichi ci sono ma la metrica scelta manca (MPV non registrata)
        int carichiSerie = serie.Select(s => Math.Round(s.CaricoKg, 2)).Distinct().Count();
        int carichiConValore = puntiCv.Select(p => Math.Round(p.CaricoKg, 2)).Distinct().Count();
        if (metrica == MetricaPrincipale.Mpv && carichiSerie >= CalcoloProfili.CarichiMinimi
            && carichiConValore < CalcoloProfili.CarichiMinimi)
            throw new ArgumentException("le serie di questa sessione non hanno l'MPV (ad esempio perché importate da un " +
                                        "riepilogo). Per creare il profilo scegli «velocità media» come metrica principale " +
                                        "nelle Impostazioni.");

        var caricoVelocita = CalcoloProfili.CaricoVelocita(puntiCv, esercizio.MvtMs, metrica);
        ProfiloForzaVelocita? forzaVelocita = null;
        string? avviso = null;
        try
        {
            forzaVelocita = CalcoloProfili.ForzaVelocita(puntiFv, massaCorporeaKg);
        }
        catch (ArgumentException e)
        {
            avviso = $"Profilo forza-velocità non calcolato: {e.Message}";
        }
        return new ProfiliCalcolati(caricoVelocita, forzaVelocita, avviso);
    }
}
