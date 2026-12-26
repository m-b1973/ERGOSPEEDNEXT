using System.Globalization;
using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;

namespace ErgoSpeed.Live;

/// <summary>
/// Una ripetizione nella modifica: da quale serie salvata viene (Id e numero lì) e che cosa le si assegna.
/// </summary>
public sealed record RipetizioneDaModificare(long SerieId, int Numero, long EsercizioId, double CaricoKg, bool Esclusa);

/// <summary>Cosa verrà scritto e, in italiano, cosa cambia e a cosa fare attenzione. Si applica solo dopo la conferma.</summary>
public sealed record AnteprimaCorrezione(CorrezioneArchivio Correzione, IReadOnlyList<string> Cambiamenti,
    IReadOnlyList<string> Avvisi)
{
    public bool NienteDaFare => Cambiamenti.Count == 0;
}

/// <summary>
/// Modifiche dopo il salvataggio. Si assegnano a ogni ripetizione esercizio, carico ed esclusione; il programma ne ricava
/// l'operazione: le ripetizioni consecutive con lo stesso esercizio e carico formano una serie, quindi assegnare valori
/// diversi divide la serie e riportare le parti di una divisione agli stessi valori le riunisce. Le ripetizioni si
/// ricalcolano dai campioni come nell'importazione dei grezzi; le serie importate da riepilogo, senza campioni, tengono le
/// loro misure. I profili creati dalla sessione si ricalcolano (o si eliminano, se non sono più calcolabili). La massa
/// corporea si corregge per tutta la sessione. Niente viene scritto finché non si chiama Applica.
/// </summary>
public sealed class CorrezioneSerie(Archivio archivio)
{
    private static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");

    /// <summary>Margine prima della ripetizione successiva a cui si tagliano i campioni: l'atleta lì è fermo.</summary>
    public const double MargineTaglioS = 0.2;

    public void Applica(AnteprimaCorrezione anteprima) => archivio.ApplicaCorrezione(anteprima.Correzione);

    /// <summary>
    /// Le serie che si modificano insieme a quella scelta: lei e le parti della stessa divisione che le stanno accanto, in
    /// ordine. Le serie registrate separatamente restano separate.
    /// </summary>
    public static IReadOnlyList<RiepilogoSerie> Gruppo(IReadOnlyList<RiepilogoSerie> serie, long serieId)
    {
        var ordinate = serie.OrderBy(s => s.Ordine).ToList();
        int i = ordinate.FindIndex(s => s.Id == serieId);
        if (i < 0) return [];
        if (ordinate[i].DivisaDa is not { } gruppo) return [ordinate[i]];
        int da = i, a = i;
        while (da > 0 && ordinate[da - 1].DivisaDa == gruppo) da--;
        while (a < ordinate.Count - 1 && ordinate[a + 1].DivisaDa == gruppo) a++;
        return ordinate.GetRange(da, a - da + 1);
    }

    /// <summary>
    /// Prepara la modifica di un gruppo di serie (vedi Gruppo): le ripetizioni nell'ordine delle serie e, in ciascuna, dei
    /// numeri. ArgumentException se le ripetizioni non corrispondono al gruppo o una serie resterebbe vuota.
    /// </summary>
    public AnteprimaCorrezione PreparaModifica(IReadOnlyList<RipetizioneDaModificare> ripetizioni, DateTime oggi)
    {
        if (ripetizioni.Count == 0) throw new ArgumentException("Nessuna ripetizione da modificare.");
        foreach (var r in ripetizioni) ValidaCarico(r.CaricoKg);
        var vecchie = ripetizioni.Select(r => r.SerieId).Distinct().Select(id => archivio.LeggiSerie(id))
            .OrderBy(x => x.Ordine).ToList();
        if (vecchie.Select(x => x.SessioneId).Distinct().Count() > 1)
            throw new ArgumentException("Si modificano insieme solo serie della stessa sessione.");
        var c = new Contesto(archivio, vecchie[0].SessioneId);
        var attese = vecchie.SelectMany(x => x.Ripetizioni.Select(r => (x.Id, r.Misure.Numero))).ToList();
        if (!attese.SequenceEqual(ripetizioni.Select(r => (r.SerieId, r.Numero))))
            throw new ArgumentException("Le ripetizioni non corrispondono alle serie salvate: riapri la modifica.");
        foreach (var r in ripetizioni) c.Esercizio(r.EsercizioId);

        // le ripetizioni consecutive con lo stesso esercizio e carico formano una serie
        var parti = new List<(int Da, int Quante)>();
        for (int i = 0; i < ripetizioni.Count; i++)
        {
            if (i > 0 && StessaSerie(ripetizioni[i - 1], ripetizioni[i])) parti[^1] = (parti[^1].Da, parti[^1].Quante + 1);
            else parti.Add((i, 1));
        }

        var tutte = vecchie.SelectMany(x => x.Ripetizioni).ToList();
        var origine = vecchie.SelectMany(x => x.Ripetizioni.Select(_ => x)).ToList();
        bool invariata = parti.Count == vecchie.Count && parti.Select((p, j) =>
            p.Quante == vecchie[j].Ripetizioni.Count && origine[p.Da].Id == vecchie[j].Id
            && ripetizioni[p.Da].EsercizioId == vecchie[j].EsercizioId
            && Math.Abs(ripetizioni[p.Da].CaricoKg - vecchie[j].CaricoKg) < 1e-9
            && Enumerable.Range(p.Da, p.Quante).All(i => ripetizioni[i].Esclusa == tutte[i].Esclusa)).All(x => x);
        if (invariata) return new AnteprimaCorrezione(new CorrezioneArchivio(c.Sessione.Id), [], []);

        bool conCampioni = vecchie.All(x => x.Campioni.Count > 0);
        IReadOnlyList<Campione> campioni = conCampioni ? vecchie.SelectMany(x => x.Campioni).ToList() : [];
        bool cambianoLeSerie = parti.Count > 1 || vecchie.Count > 1;
        var tagli = parti.Skip(1).Select(p => TempoDelTaglio(tutte, p.Da)).ToList();
        int primoOrdine = vecchie[0].Ordine;
        long gruppo = vecchie[0].DivisaDa ?? vecchie[0].Id;
        string data = oggi.ToString("dd/MM/yyyy", It);
        double massa = c.Sessione.MassaCorporeaKg;

        var cambiamenti = new List<string>();
        var avvisi = new List<string>();
        var riscritte = new List<SerieRiscritta>();
        var aggiunte = new List<SerieAggiunta>();
        var righeParti = new List<string>();
        for (int j = 0; j < parti.Count; j++)
        {
            var (da, quante) = parti[j];
            var scelta = ripetizioni[da];
            var esercizio = c.Esercizio(scelta.EsercizioId);
            var sorgente = origine[da];
            var vecchieParte = Rinumera(Enumerable.Range(da, quante)
                .Select(i => tutte[i] with { Esclusa = ripetizioni[i].Esclusa }));
            IReadOnlyList<Campione> campioniParte = !conCampioni ? []
                : campioni.Where(k => (j == 0 || k.TempoS >= tagli[j - 1]) && (j == parti.Count - 1 || k.TempoS < tagli[j]))
                    .ToList();
            // se cambiano solo le esclusioni le misure restano quelle salvate: rianalizzare una serie di una versione
            // precedente potrebbe cambiare il numero di ripetizioni e far perdere proprio l'esclusione appena scelta
            bool soloEsclusioni = !cambianoLeSerie && esercizio.Id == sorgente.EsercizioId
                                  && Math.Abs(scelta.CaricoKg - sorgente.CaricoKg) < 1e-9;
            var (nuove, riferimento, profiloId) = Rianalizza(c, sorgente, esercizio, scelta.CaricoKg, massa,
                soloEsclusioni ? [] : campioniParte, vecchieParte, esercizio.Id == sorgente.EsercizioId);
            int ordine = primoOrdine + j;
            if (nuove.Count == 0)
                throw new ArgumentException($"La serie {ordine} resterebbe senza ripetizioni: cambia la selezione.");

            string descrizione = $"{esercizio.Nome}, {Kg(scelta.CaricoKg)}, {Ripetizioni(nuove.Count)}" + Escluse(nuove);
            string nota;
            if (!cambianoLeSerie)
            {
                var voci = Voci(c, sorgente, esercizio.Id, scelta.CaricoKg, tutte, ripetizioni);
                nota = $"{data}: {string.Join(", ", voci)}";
                cambiamenti.Add($"Serie {ordine}: {string.Join(", ", voci)}{RipetizioniCambiate(quante, nuove.Count)}");
            }
            else
            {
                nota = parti.Count == 1
                    ? $"{data}: parti riunite ({descrizione})"
                    : $"{data}: parte {j + 1} di {parti.Count} della serie {primoOrdine} divisa ({descrizione})";
                righeParti.Add($"Serie {ordine}{(j >= vecchie.Count ? " (nuova)" : "")}: {descrizione}");
            }
            if (conCampioni && !soloEsclusioni && nuove.Count != quante)
                avvisi.Add($"Serie {ordine}: rianalizzata dà {Ripetizioni(nuove.Count)} invece di {quante}. Succede con le serie " +
                           "salvate da versioni precedenti (la salita iniziale oggi non conta) o con un taglio vicino a una " +
                           "ripetizione: controlla la traccia dopo il salvataggio.");
            if (vecchieParte.Any(v => v.Esclusa) && nuove.Count != quante)
                avvisi.Add($"Serie {ordine}: il numero di ripetizioni cambia, quindi le esclusioni sono state tolte.");

            long? divisaDa = parti.Count > 1 ? gruppo : null;
            if (j < vecchie.Count)
            {
                riscritte.Add(new SerieRiscritta(vecchie[j].Id, esercizio.Id, scelta.CaricoKg, riferimento, profiloId, nuove,
                    cambianoLeSerie && conCampioni ? campioniParte : null, nota, divisaDa));
                c.Dopo[vecchie[j].Id] = new SerieDopo(vecchie[j].Id, esercizio.Id, scelta.CaricoKg, nuove);
            }
            else
            {
                aggiunte.Add(new SerieAggiunta(new SerieDaSalvare(sorgente.SessioneId, esercizio.Id, scelta.CaricoKg,
                        sorgente.Stato, riferimento, sorgente.SogliaUsata, sorgente.Metrica, campioniParte, nuove,
                        sorgente.Origine, sorgente.FileOrigine, null, profiloId), ordine - 1, nota, divisaDa));
                c.Dopo[-j] = new SerieDopo(-j, esercizio.Id, scelta.CaricoKg, nuove);
            }
        }
        var tolte = vecchie.Skip(parti.Count).Select(x => x.Id).ToList();
        foreach (long id in tolte) c.Dopo.Remove(id);

        if (cambianoLeSerie)
        {
            string chi = vecchie.Count == 1 ? $"La serie {primoOrdine}" : $"Le serie {primoOrdine}–{vecchie[^1].Ordine}";
            cambiamenti.Add(parti.Count == 1 ? $"{chi} tornano a essere una sola serie"
                : vecchie.Count == 1 ? $"{chi} diventa {parti.Count} serie"
                : $"{chi} diventano {parti.Count} serie");
            cambiamenti.AddRange(righeParti);
            int scarto = parti.Count - vecchie.Count;
            if (scarto != 0 && c.Serie.Any(x => x.Ordine > vecchie[^1].Ordine))
                cambiamenti.Add(scarto > 0
                    ? $"Le serie successive scalano di {(scarto == 1 ? "un posto" : $"{scarto} posti")}"
                    : $"Le serie successive salgono di {(scarto == -1 ? "un posto" : $"{-scarto} posti")}");
            if (parti.Count > 1)
            {
                if (parti.Count > 2 && parti.Any(p => p.Quante == 1))
                    avvisi.Add("Una ripetizione da sola diventa una serie: controlla di non aver sbagliato la selezione.");
                avvisi.Add("Le parti sono state eseguite una dopo l'altra: tienine conto se le confronti con serie fatte a parte.");
            }
        }

        var toccati = vecchie.Select(x => x.EsercizioId).Concat(ripetizioni.Select(r => r.EsercizioId)).ToHashSet();
        var profili = RicalcolaProfili(c, toccati, massa, cambiamenti, avvisi);
        return new AnteprimaCorrezione(new CorrezioneArchivio(c.Sessione.Id, Riscritte: riscritte, Aggiunte: aggiunte,
            SerieTolte: tolte, Profili: profili), cambiamenti, avvisi);
    }

    /// <summary>Massa corporea della sessione corretta: forze e potenze di tutte le serie e i profili si ricalcolano.</summary>
    public AnteprimaCorrezione PreparaMassa(long sessioneId, double massaCorporeaKg, DateTime oggi)
    {
        Archivio.ValidaMassa(massaCorporeaKg);
        var c = new Contesto(archivio, sessioneId);
        if (Math.Abs(massaCorporeaKg - c.Sessione.MassaCorporeaKg) < 1e-9)
            return new AnteprimaCorrezione(new CorrezioneArchivio(sessioneId), [], []);
        string voce = $"massa corporea {Kg(c.Sessione.MassaCorporeaKg)} → {Kg(massaCorporeaKg)}";
        var cambiamenti = new List<string> { $"Massa corporea della sessione: {Kg(c.Sessione.MassaCorporeaKg)} → " +
                                             $"{Kg(massaCorporeaKg)}: forze e potenze di tutte le serie si ricalcolano" };
        var avvisi = new List<string>();
        var riscritte = new List<SerieRiscritta>();
        foreach (var riepilogo in c.Serie)
        {
            var serie = archivio.LeggiSerie(riepilogo.Id);
            var esercizio = c.Esercizio(serie.EsercizioId);
            var (nuove, riferimento, profiloId) = Rianalizza(c, serie, esercizio, serie.CaricoKg, massaCorporeaKg,
                serie.Campioni, serie.Ripetizioni, stessoEsercizio: true);
            riscritte.Add(new SerieRiscritta(serie.Id, serie.EsercizioId, serie.CaricoKg, riferimento, profiloId, nuove,
                Nota: $"{oggi.ToString("dd/MM/yyyy", It)}: {voce}"));
            c.Dopo[serie.Id] = new SerieDopo(serie.Id, serie.EsercizioId, serie.CaricoKg, nuove);
            if (serie.Campioni.Count > 0 && nuove.Count != serie.Ripetizioni.Count)
                avvisi.Add($"Serie {serie.Ordine}: rianalizzata dà {Ripetizioni(nuove.Count)} invece di {serie.Ripetizioni.Count} " +
                           "(serie salvata da una versione precedente).");
        }
        var profili = RicalcolaProfili(c, null, massaCorporeaKg, cambiamenti, avvisi);
        return new AnteprimaCorrezione(new CorrezioneArchivio(sessioneId, massaCorporeaKg, riscritte, Profili: profili),
            cambiamenti, avvisi);
    }

    /// <summary>
    /// Elimina una sola serie: le altre della sessione restano e le seguenti salgono di un posto. I profili della sessione si
    /// ricalcolano solo se la serie aveva ripetizioni valide. L'unica serie non si toglie da qui: resterebbe una sessione vuota.
    /// </summary>
    public AnteprimaCorrezione PreparaEliminazione(long serieId)
    {
        var serie = archivio.LeggiSerie(serieId, conCampioni: false);
        var c = new Contesto(archivio, serie.SessioneId);
        var riepilogo = c.Riepilogo(serieId);
        if (c.Serie.Count == 1)
            throw new ArgumentException("È l'unica serie della sessione: per cancellarla usa «Elimina sessione».");
        c.Dopo.Remove(serieId);
        var cambiamenti = new List<string>
        {
            $"Serie {serie.Ordine} eliminata: {riepilogo.NomeEsercizio}, {Kg(serie.CaricoKg)}, {Ripetizioni(serie.Ripetizioni.Count)}{Escluse(serie.Ripetizioni)}",
        };
        var avvisi = new List<string>();
        IReadOnlyList<ProfiloRiscritto> profili = serie.Ripetizioni.Any(r => !r.Esclusa)
            ? RicalcolaProfili(c, new HashSet<long> { serie.EsercizioId }, c.Sessione.MassaCorporeaKg, cambiamenti, avvisi) : [];
        return new AnteprimaCorrezione(new CorrezioneArchivio(serie.SessioneId, SerieTolte: [serieId], Profili: profili), cambiamenti, avvisi);
    }

    private static bool StessaSerie(RipetizioneDaModificare a, RipetizioneDaModificare b) =>
        a.EsercizioId == b.EsercizioId && Math.Abs(a.CaricoKg - b.CaricoKg) < 1e-9;

    /// <summary>Cosa cambia in una serie che resta una: esercizio, carico, esclusioni.</summary>
    private static List<string> Voci(Contesto c, SerieSalvata serie, long esercizioId, double carico,
        IReadOnlyList<RipetizioneArchiviata> tutte, IReadOnlyList<RipetizioneDaModificare> scelte)
    {
        var voci = new List<string>();
        if (esercizioId != serie.EsercizioId)
            voci.Add($"esercizio {c.Esercizio(serie.EsercizioId).Nome} → {c.Esercizio(esercizioId).Nome}");
        if (Math.Abs(carico - serie.CaricoKg) > 1e-9) voci.Add($"carico {Kg(serie.CaricoKg)} → {Kg(carico)}");
        var escluse = Enumerable.Range(0, scelte.Count).Where(i => scelte[i].Esclusa && !tutte[i].Esclusa).Select(i => scelte[i].Numero).ToList();
        var incluse = Enumerable.Range(0, scelte.Count).Where(i => !scelte[i].Esclusa && tutte[i].Esclusa).Select(i => scelte[i].Numero).ToList();
        if (escluse.Count > 0) voci.Add((escluse.Count == 1 ? "esclusa la ripetizione " : "escluse le ripetizioni ") + string.Join(", ", escluse));
        if (incluse.Count > 0) voci.Add((incluse.Count == 1 ? "di nuovo inclusa la ripetizione " : "di nuovo incluse le ripetizioni ") + string.Join(", ", incluse));
        return voci;
    }

    private static string Escluse(IReadOnlyList<RipetizioneArchiviata> ripetizioni)
    {
        int n = ripetizioni.Count(r => r.Esclusa);
        return n == 0 ? "" : n == 1 ? " (1 esclusa)" : $" ({n} escluse)";
    }

    /// <summary>
    /// Dove tagliare i campioni per dividere dopo la ripetizione indicata (contata da 1): poco prima che cominci la
    /// successiva, quando l'atleta è fermo (squat in piedi, trazioni appeso), comunque dopo la fine di questa.
    /// </summary>
    public static double TempoDelTaglio(IReadOnlyList<RipetizioneArchiviata> ripetizioni, int dopoRipetizione)
    {
        var a = ripetizioni[dopoRipetizione - 1].Misure;
        var b = ripetizioni[dopoRipetizione].Misure;
        double fine = Math.Max(a.Concentrica.InizioS + a.Concentrica.DurataS,
            a.Eccentrica is { } e ? e.InizioS + e.DurataS : double.MinValue);
        double inizio = Math.Min(b.Concentrica.InizioS, b.Eccentrica?.InizioS ?? double.MaxValue);
        return inizio - Math.Min(MargineTaglioS, Math.Max(0, inizio - fine) / 2);
    }

    // ---- ricalcolo

    private sealed record SerieDopo(long Id, long EsercizioId, double CaricoKg, IReadOnlyList<RipetizioneArchiviata> Ripetizioni);

    /// <summary>La sessione com'è e, in Dopo, come sarà: le serie non toccate restano come sono.</summary>
    private sealed class Contesto
    {
        private readonly Dictionary<long, Esercizio> _esercizi;
        private readonly Archivio _archivio;
        private readonly Dictionary<long, ProfiloSalvato?> _riferimenti = [];

        public Contesto(Archivio archivio, long sessioneId)
        {
            _archivio = archivio;
            Sessione = archivio.LeggiSessione(sessioneId);
            Serie = archivio.SerieDellaSessione(sessioneId);
            _esercizi = archivio.Esercizi().ToDictionary(e => e.Id);
            Rilevamento = archivio.LeggiRilevamento();
            Preferenze = archivio.LeggiPreferenze();
            Profili = archivio.ProfiliDellaSessione(sessioneId);
            Dopo = Serie.ToDictionary(s => s.Id, s => new SerieDopo(s.Id, s.EsercizioId, s.CaricoKg,
                archivio.LeggiSerie(s.Id, conCampioni: false).Ripetizioni));
        }

        public RiepilogoSessione Sessione { get; }
        public IReadOnlyList<RiepilogoSerie> Serie { get; }
        public ImpostazioniRilevamento Rilevamento { get; }
        public Preferenze Preferenze { get; }
        public IReadOnlyList<ProfiloSalvato> Profili { get; }
        public Dictionary<long, SerieDopo> Dopo { get; }

        public Esercizio Esercizio(long id) =>
            _esercizi.TryGetValue(id, out var e) ? e : throw new ArgumentException("Esercizio non trovato nella libreria.");

        public ProfiloSalvato? ProfiloDiRiferimento(long id)
        {
            if (!_riferimenti.TryGetValue(id, out var profilo)) _riferimenti[id] = profilo = _archivio.LeggiProfilo(id);
            return profilo;
        }

        public RiepilogoSerie Riepilogo(long id) =>
            Serie.FirstOrDefault(s => s.Id == id) ?? throw new KeyNotFoundException($"Serie {id} non trovata.");
    }

    /// <summary>
    /// Ripetizioni della serie con esercizio, carico e massa indicati. Con i campioni si rianalizza tutto; senza (serie da
    /// riepilogo) restano le misure vecchie e si rivaluta solo la perdita. Le esclusioni restano se il numero di
    /// ripetizioni non cambia. Il profilo come riferimento della perdita resta solo con lo stesso esercizio.
    /// </summary>
    private static (List<RipetizioneArchiviata> Ripetizioni, string Riferimento, long? ProfiloId) Rianalizza(Contesto c,
        SerieSalvata serie, Esercizio esercizio, double caricoKg, double massaCorporeaKg, IReadOnlyList<Campione> campioni,
        IReadOnlyList<RipetizioneArchiviata> vecchie, bool stessoEsercizio)
    {
        var parametri = ParametriEsercizio.Da(esercizio, c.Rilevamento);
        double massaSistema = caricoKg + esercizio.QuotaMassaCorporea * massaCorporeaKg;
        IReadOnlyList<Ripetizione> misure = campioni.Count > 0
            ? AnalisiSerie.Analizza(campioni, parametri, massaSistema)
            : vecchie.Select(v => v.Misure).ToList();
        HashSet<int> escluse = misure.Count == vecchie.Count
            ? vecchie.Where(v => v.Esclusa).Select(v => v.Misure.Numero).ToHashSet()
            : [];

        ProfiloCaricoVelocita? profilo = null;
        long? profiloId = null;
        if (stessoEsercizio && serie.ProfiloId is { } id && serie.Riferimento == "profilo")
        {
            // il profilo usato allora (di solito di una sessione precedente); se questa correzione lo ricalcola, vale com'era
            profilo = c.ProfiloDiRiferimento(id)?.CaricoVelocita;
            profiloId = profilo is null ? null : id;
        }
        var impostazioni = new ImpostazioniSerie(parametri, caricoKg, massaSistema, serie.Metrica,
            new ImpostazioniPerdita(serie.SogliaUsata, R2Minimo: c.Preferenze.R2Minimo), profilo);
        var valutate = ValutazionePerdita.Valuta(misure, escluse, impostazioni);
        var ripetizioni = valutate.Select(v => new RipetizioneArchiviata(v.Misure, v.Esclusa, v.Perdita?.Perdita)).ToList();
        string riferimento = serie.Origine == OrigineSerie.ImportataRiepilogo ? serie.Riferimento
            : valutate.Any(v => v.Perdita?.Tipo == TipoRiferimento.Profilo) ? "profilo" : "serie";
        return (ripetizioni, riferimento, riferimento == "profilo" ? profiloId : null);
    }

    /// <summary>
    /// Ricalcola i profili creati dalla sessione per gli esercizi toccati (tutti se toccati è null), dalle serie come
    /// saranno dopo la correzione. Quelli non più calcolabili si eliminano.
    /// </summary>
    private static List<ProfiloRiscritto> RicalcolaProfili(Contesto c, IReadOnlySet<long>? toccati, double massaCorporeaKg,
        List<string> cambiamenti, List<string> avvisi)
    {
        var elenco = new List<ProfiloRiscritto>();
        foreach (var p in c.Profili.Where(p => toccati is null || toccati.Contains(p.EsercizioId)))
        {
            var esercizio = c.Esercizio(p.EsercizioId);
            string nome = $"Profilo di {esercizio.Nome}";
            var serie = c.Dopo.Values.Where(s => s.EsercizioId == p.EsercizioId)
                .Select(s => new SeriePerProfilo(s.CaricoKg, s.Ripetizioni)).ToList();
            try
            {
                var nuovi = CreazioneProfilo.Calcola(serie, esercizio, p.CaricoVelocita.Metrica, massaCorporeaKg, p.Profondita);
                elenco.Add(new ProfiloRiscritto(p.Id, nuovi.CaricoVelocita, nuovi.ForzaVelocita));
                var voci = new List<string> { $"1RM {Kg(p.CaricoVelocita.UnoRmKg)} → {Kg(nuovi.CaricoVelocita.UnoRmKg)}" };
                if (p.ForzaVelocita is { } fv && nuovi.ForzaVelocita is { } fvNuovo)
                    voci.Add($"Pmax {fv.PmaxW.ToString("0", It)} → {fvNuovo.PmaxW.ToString("0", It)} W");
                cambiamenti.Add($"{nome}: {string.Join(", ", voci)}");
                if (p.ForzaVelocita is not null && nuovi.ForzaVelocita is null && nuovi.AvvisoForzaVelocita is { } motivo)
                    avvisi.Add($"{nome}: il forza-velocità non resta. {motivo}");
            }
            catch (ArgumentException e)
            {
                elenco.Add(new ProfiloRiscritto(p.Id, null, null));
                cambiamenti.Add($"{nome}: verrà eliminato");
                avvisi.Add($"{nome}: non si può più calcolare ({e.Message.TrimEnd('.')}), quindi verrà eliminato.");
            }
        }
        return elenco;
    }

    // ---- testi e supporto

    private static void ValidaCarico(double kg)
    {
        if (!(kg >= 0 && kg <= 1000)) throw new ArgumentException("Carico non valido: inserire un valore tra 0 e 1000 kg.");
    }

    private static List<RipetizioneArchiviata> Rinumera(IEnumerable<RipetizioneArchiviata> ripetizioni) =>
        ripetizioni.Select((r, i) => r with { Misure = r.Misure with { Numero = i + 1 } }).ToList();

    private static string RipetizioniCambiate(int prima, int dopo) =>
        prima == dopo ? "" : $" ({Ripetizioni(dopo)} invece di {prima})";

    private static string Ripetizioni(int n) => n == 1 ? "1 ripetizione" : $"{n} ripetizioni";

    private static string Kg(double kg) => kg.ToString("0.#", It) + " kg";
}
