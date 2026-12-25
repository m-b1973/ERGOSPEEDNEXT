using ErgoSpeed.Analysis.Segnale;

namespace ErgoSpeed.Analysis.Ripetizioni;

public enum MetricaPrincipale { Mpv, VelocitaMedia }

public sealed record Ripetizione(int Numero, MisureFase Concentrica, MisurePropulsive Propulsiva, MisureFase? Eccentrica)
{
    public double Valore(MetricaPrincipale metrica) =>
        metrica == MetricaPrincipale.Mpv ? Propulsiva.MpvMs : Concentrica.VelocitaMediaMs;

    /// <summary>Misure da accelerazione della salita; null nelle serie importate da riepilogo.</summary>
    public MisureDinamiche? DinamicaConcentrica { get; init; }

    /// <summary>Misure da accelerazione della discesa; null senza discesa o nelle serie importate.</summary>
    public MisureDinamiche? DinamicaEccentrica { get; init; }

    /// <summary>
    /// Dalla posizione iniziale al punto più basso: la profondità, confrontabile anche tra squat e salti. NaN negli esercizi
    /// che iniziano in salita e nelle serie importate da riepilogo, come le due misure qui sotto.
    /// </summary>
    public double EccentricoDaInizialeMm { get; init; } = double.NaN;

    /// <summary>
    /// Quanto il punto più alto sta oltre la posizione iniziale (punte, salto); negativo se ci si ferma prima. Nei salti
    /// comprende il volo, anche se la salita finisce allo stacco.
    /// </summary>
    public double ConcentricoOltreInizialeMm { get; init; } = double.NaN;

    /// <summary>Quanto prima della soglia di velocità il carico ha smesso di scendere; 0 senza una discesa prima della salita.</summary>
    public double AnticipoInversioneS { get; init; }

    /// <summary>Dall'inversione al picco di velocità. Concentrica.TempoAlPiccoS parte invece dalla soglia, come tutte le altre misure.</summary>
    public double TempoAlPiccoS => Concentrica.TempoAlPiccoS + AnticipoInversioneS;

    /// <summary>Discesa totale meno quella dalla posizione iniziale: quanto più in alto è cominciata, per la salita precedente.</summary>
    public double EccentricoParzialeMm => (Eccentrica?.AmpiezzaMm ?? double.NaN) - EccentricoDaInizialeMm;
}

/// <summary>
/// Ripetizioni di una serie e, a parte, i movimenti che non contano (inizio e fine in secondi): le salite iniziali e gli
/// atterraggi ammortizzati dopo un salto.
/// </summary>
public sealed record EsitoAnalisi(IReadOnlyList<Ripetizione> Ripetizioni, IReadOnlyList<(double InizioS, double FineS)> SaliteIniziali,
    IReadOnlyList<(double InizioS, double FineS)> Atterraggi);

public static class AnalisiSerie
{
    /// <summary>
    /// Calcola le ripetizioni di una serie. Se tempoCorrenteS è indicato (modalità dal vivo) conta solo le fasi
    /// chiuse. Il sensore invia un campione per millimetro, o uno ogni 0,224 s da fermo, consegnandoli a gruppi
    /// di 8: se da più di AttesaCampioneFermoS non arrivano campioni, il filo è fermo e si aggiunge un campione
    /// all'ultima posizione fino a tempoCorrenteS, così l'ultima fase si chiude senza aspettare il gruppo successivo.
    /// Negli esercizi che iniziano in discesa le salite prima della prima discesa non contano: è l'atleta che si alza o
    /// stacca il bilanciere. Negli altri non conta la salita per mettersi in posizione, come quella fino alla sbarra.
    /// </summary>
    public static IReadOnlyList<Ripetizione> Analizza(IReadOnlyList<Campione> campioni, ParametriRilevamento p,
        double massaSistemaKg, double? tempoCorrenteS = null) =>
        AnalizzaTutto(campioni, p, massaSistemaKg, tempoCorrenteS).Ripetizioni;

    /// <summary>Come Analizza, con anche le salite iniziali scartate, per farle vedere a chi si allena.</summary>
    public static EsitoAnalisi AnalizzaTutto(IReadOnlyList<Campione> campioni, ParametriRilevamento p,
        double massaSistemaKg, double? tempoCorrenteS = null)
    {
        bool dalVivo = tempoCorrenteS is not null;
        IReadOnlyList<Campione> dati = campioni;
        if (dalVivo && campioni.Count > 0 && tempoCorrenteS!.Value - campioni[^1].TempoS > p.AttesaCampioneFermoS)
            dati = [.. campioni, new Campione(tempoCorrenteS.Value, campioni[^1].PosizioneMm)];

        var segnale = ElaborazioneSegnale.Elabora(dati);
        var fasi = RilevatoreFasi.Trova(segnale, p, soloChiuse: dalVivo);

        var ripetizioni = new List<Ripetizione>();
        int prima = PrimaFaseUtile(segnale, fasi, p);
        for (int k = prima; k < fasi.Count; k++)
        {
            if (fasi[k].Verso != VersoFase.Concentrica) continue;
            int vicina = p.IniziaConEccentrica ? k - 1 : k + 1;
            Fase? eccentrica = vicina >= 0 && vicina < fasi.Count && fasi[vicina].Verso == VersoFase.Eccentrica
                ? fasi[vicina]
                : null;

            ripetizioni.Add(new Ripetizione(
                ripetizioni.Count + 1,
                CalcoloMisure.MisuraFase(segnale, fasi[k], p),
                CalcoloMisure.MisuraPropulsiva(segnale, fasi[k], p, massaSistemaKg),
                eccentrica is null ? null : CalcoloMisure.MisuraFase(segnale, eccentrica, p))
            {
                DinamicaConcentrica = CalcoloDinamica.Misura(segnale, fasi[k], p, massaSistemaKg),
                DinamicaEccentrica = eccentrica is null ? null : CalcoloDinamica.Misura(segnale, eccentrica, p, massaSistemaKg),
            });
        }
        var daIniziale = PosizioneIniziale.Misura(segnale, ripetizioni, p.ConcentricaVersoAlto, p.IniziaConEccentrica);
        for (int i = 0; i < ripetizioni.Count; i++)
            ripetizioni[i] = ripetizioni[i] with
            {
                Eccentrica = ripetizioni[i].Eccentrica is { } e && double.IsFinite(daIniziale[i].Totale)
                    ? e with { AmpiezzaMm = daIniziale[i].Totale } : ripetizioni[i].Eccentrica,
                EccentricoDaInizialeMm = daIniziale[i].Discesa,
                ConcentricoOltreInizialeMm = daIniziale[i].Salita,
            };
        var atterraggi = TogliAtterraggi(ripetizioni);
        for (int i = 0; i < ripetizioni.Count; i++)
            ripetizioni[i] = Salto.FinoAlloStacco(segnale, ripetizioni[i], p, massaSistemaKg) with
            {
                AnticipoInversioneS = Inversione.AnticipoS(segnale, ripetizioni[i], p.ConcentricaVersoAlto),
            };
        double Tempo(int i) => segnale.T0 + i / segnale.Fs;
        return new EsitoAnalisi(ripetizioni, fasi.Take(prima).Where(f => f.Verso == VersoFase.Concentrica)
            .Select(f => (Tempo(f.Inizio), Tempo(f.Fine))).ToList(), atterraggi);
    }

    /// <summary>Quota della profondità abituale sotto la quale, dopo un salto, ci si sta solo ammortizzando (nelle prove 0,3–0,45).</summary>
    private const double QuotaAmmortizzata = 0.6;

    /// <summary>
    /// Dopo un salto singolo ci si piega per ammortizzare e ci si rialza: sembra una ripetizione, ma non lo è. È così se la
    /// discesa comincia in volo, arriva molto meno in basso delle ripetizioni precedenti e la salita non è un altro salto.
    /// Toglie questi movimenti, rinumera le ripetizioni e restituisce gli intervalli tolti.
    /// </summary>
    private static List<(double InizioS, double FineS)> TogliAtterraggi(List<Ripetizione> ripetizioni)
    {
        var tolti = new List<(double, double)>();
        var valide = new List<Ripetizione>();
        foreach (var r in ripetizioni)
        {
            var profondita = valide.Select(v => v.EccentricoDaInizialeMm).Where(double.IsFinite).Order().ToList();
            if (profondita.Count > 0 && r.EccentricoParzialeMm > Salto.AltezzaMinimaMm && r.ConcentricoOltreInizialeMm < Salto.AltezzaMinimaMm
                && r.EccentricoDaInizialeMm < QuotaAmmortizzata * profondita[profondita.Count / 2])
                tolti.Add(IntervalloRipetizione.Di(r));
            else valide.Add(r with { Numero = valide.Count + 1 });
        }
        ripetizioni.Clear();
        ripetizioni.AddRange(valide);
        return tolti;
    }

    /// <summary>Sosta minima tra la salita per mettersi in posizione e la prima ripetizione.</summary>
    private const double SostaInPosizioneS = 1;

    /// <summary>
    /// Esercizi che iniziano in discesa: si parte dalla prima discesa. Negli altri la prima salita è una ripetizione solo se poi si torna giù. Se la salita successiva
    /// comincia, dopo una sosta, ancora oltre metà strada, era quella per raggiungere la posizione di partenza (nelle
    /// trazioni, da terra alla sbarra).
    /// </summary>
    private static int PrimaFaseUtile(SegnaleFiltrato s, IReadOnlyList<Fase> fasi, ParametriRilevamento p)
    {
        if (p.IniziaConEccentrica) return fasi.TakeWhile(f => f.Verso != VersoFase.Eccentrica).Count();
        var salite = Enumerable.Range(0, fasi.Count).Where(i => fasi[i].Verso == VersoFase.Concentrica).ToList();
        int prima = 0;
        for (; prima + 1 < salite.Count; prima++)
        {
            Fase questa = fasi[salite[prima]], prossima = fasi[salite[prima + 1]];
            double salita = s.PosizioneM[questa.Fine] - s.PosizioneM[questa.Inizio];
            double rimasta = s.PosizioneM[prossima.Inizio] - s.PosizioneM[questa.Inizio];
            if (rimasta / salita < 0.5 || (prossima.Inizio - questa.Fine) / s.Fs < SostaInPosizioneS) break;
        }
        return salite.Count == 0 ? 0 : salite[prima];
    }
}
