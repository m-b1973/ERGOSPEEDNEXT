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
/// Ripetizioni di una serie e, a parte, i movimenti che non contano (inizio e fine in secondi): le salite iniziali, gli
/// atterraggi ammortizzati dopo un salto e le ripetizioni sotto lo spostamento minimo dell'esercizio.
/// </summary>
public sealed record EsitoAnalisi(IReadOnlyList<Ripetizione> Ripetizioni, IReadOnlyList<(double InizioS, double FineS)> SaliteIniziali,
    IReadOnlyList<(double InizioS, double FineS)> Atterraggi, IReadOnlyList<(double InizioS, double FineS)> SottoMinimo);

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

            ripetizioni.Add(DaFasi(segnale, ripetizioni.Count + 1, fasi[k], eccentrica, p, massaSistemaKg));
        }
        ConPosizioneIniziale(segnale, ripetizioni, p);
        var atterraggi = TogliAtterraggi(ripetizioni);
        var sottoMinimo = TogliSottoMinimo(ripetizioni, p);
        for (int i = 0; i < ripetizioni.Count; i++) ripetizioni[i] = Completa(segnale, ripetizioni[i], p, massaSistemaKg);
        double Tempo(int i) => segnale.T0 + i / segnale.Fs;
        return new EsitoAnalisi(ripetizioni, fasi.Take(prima).Where(f => f.Verso == VersoFase.Concentrica)
            .Select(f => (Tempo(f.Inizio), Tempo(f.Fine))).ToList(), atterraggi, sottoMinimo);
    }

    /// <summary>
    /// Le ripetizioni già riconosciute, rimisurate su un altro segnale della stessa serie con le stesse regole: inizio e fine delle
    /// fasi, stacco e fine della spinta sono quelli che si trovano su quel segnale. Quali siano le ripetizioni non si ridecide: le
    /// serie vecchie, divise o corrette restano com'erano. null se su quel segnale la salita non si riconosce.
    /// </summary>
    public static IReadOnlyList<Ripetizione?> Rimisura(SegnaleFiltrato segnale, IReadOnlyList<Ripetizione> riconosciute,
        ParametriRilevamento p, double massaSistemaKg)
    {
        if (segnale.Lunghezza < 2) return riconosciute.Select(_ => (Ripetizione?)null).ToList();
        var fasi = RilevatoreFasi.Trova(segnale, p);
        Fase? Corrispondente(MisureFase? f)
        {
            if (f is null || !double.IsFinite(f.InizioS) || !double.IsFinite(f.DurataS)) return null;
            double da = (f.InizioS - segnale.T0) * segnale.Fs, a = da + f.DurataS * segnale.Fs;
            double InComune(Fase x) => Math.Min(a, x.Fine) - Math.Max(da, x.Inizio);
            return fasi.Where(x => x.Verso == f.Verso && InComune(x) > 0).MaxBy(InComune);
        }
        var trovate = new List<Ripetizione>();
        foreach (var r in riconosciute)
            if (Corrispondente(r.Concentrica) is { } salita)
                trovate.Add(DaFasi(segnale, r.Numero, salita, Corrispondente(r.Eccentrica), p, massaSistemaKg));
        ConPosizioneIniziale(segnale, trovate, p);
        return riconosciute.Select(r => trovate.Find(t => t.Numero == r.Numero) is { } t ? Completa(segnale, t, p, massaSistemaKg) : null).ToList();
    }

    private static Ripetizione DaFasi(SegnaleFiltrato segnale, int numero, Fase salita, Fase? discesa, ParametriRilevamento p, double massaSistemaKg) =>
        new(numero,
            CalcoloMisure.MisuraFase(segnale, salita, p),
            CalcoloMisure.MisuraPropulsiva(segnale, salita, p, massaSistemaKg),
            discesa is null ? null : CalcoloMisure.MisuraFase(segnale, discesa, p))
        {
            DinamicaConcentrica = CalcoloDinamica.Misura(segnale, salita, p, massaSistemaKg),
            DinamicaEccentrica = discesa is null ? null : CalcoloDinamica.Misura(segnale, discesa, p, massaSistemaKg),
        };

    private static void ConPosizioneIniziale(SegnaleFiltrato segnale, List<Ripetizione> ripetizioni, ParametriRilevamento p)
    {
        var daIniziale = PosizioneIniziale.Misura(segnale, ripetizioni, p.ConcentricaVersoAlto, p.IniziaConEccentrica);
        for (int i = 0; i < ripetizioni.Count; i++)
            ripetizioni[i] = ripetizioni[i] with
            {
                Eccentrica = ripetizioni[i].Eccentrica is { } e && double.IsFinite(daIniziale[i].Totale)
                    ? e with { AmpiezzaMm = daIniziale[i].Totale } : ripetizioni[i].Eccentrica,
                EccentricoDaInizialeMm = daIniziale[i].Discesa,
                ConcentricoOltreInizialeMm = daIniziale[i].Salita,
            };
    }

    private static Ripetizione Completa(SegnaleFiltrato segnale, Ripetizione r, ParametriRilevamento p, double massaSistemaKg) =>
        Salto.FinoAlloStacco(segnale, r, p, massaSistemaKg) with
        {
            AnticipoInversioneS = Inversione.AnticipoS(segnale, r, p.ConcentricaVersoAlto),
        };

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

    /// <summary>
    /// Toglie le ripetizioni con la salita più corta dello spostamento minimo dell'esercizio, rinumera le altre e restituisce
    /// gli intervalli tolti. Va dopo la posizione iniziale e gli atterraggi, che si riconoscono da tutti i movimenti.
    /// </summary>
    private static List<(double InizioS, double FineS)> TogliSottoMinimo(List<Ripetizione> ripetizioni, ParametriRilevamento p)
    {
        var tolti = ripetizioni.Where(r => r.Concentrica.AmpiezzaMm < p.AmpiezzaMinimaMm).ToList();
        ripetizioni.RemoveAll(tolti.Contains);
        for (int i = 0; i < ripetizioni.Count; i++) ripetizioni[i] = ripetizioni[i] with { Numero = i + 1 };
        return tolti.Select(IntervalloRipetizione.Di).ToList();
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
        var salite = Enumerable.Range(0, fasi.Count).Where(i => fasi[i].Verso == VersoFase.Concentrica
            && Math.Abs(s.PosizioneM[fasi[i].Fine] - s.PosizioneM[fasi[i].Inizio]) * 1000 >= p.AmpiezzaMinimaMm).ToList();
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
