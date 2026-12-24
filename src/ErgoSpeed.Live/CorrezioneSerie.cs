using System.Globalization;
using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;

namespace ErgoSpeed.Live;

/// <summary>
/// Correzione di una serie salvata. EsercizioAncheAlleAltre: il nuovo esercizio va anche alle altre serie della sessione
/// che avevano lo stesso esercizio (il carico invece cambia solo in questa). La massa corporea vale per tutta la sessione.
/// </summary>
public sealed record RichiestaCorrezione(long SerieId, long EsercizioId, double CaricoKg, double MassaCorporeaKg,
    bool EsercizioAncheAlleAltre = false);

/// <summary>Esercizio e carico di una delle due parti di una divisione.</summary>
public sealed record ParteDivisione(long EsercizioId, double CaricoKg);

/// <summary>Cosa verrà scritto e, in italiano, cosa cambia e a cosa fare attenzione. Si applica solo dopo la conferma.</summary>
public sealed record AnteprimaCorrezione(CorrezioneArchivio Correzione, IReadOnlyList<string> Cambiamenti,
    IReadOnlyList<string> Avvisi)
{
    public bool NienteDaFare => Cambiamenti.Count == 0;
}

/// <summary>
/// Correzioni dopo il salvataggio (piano 10): esercizio, carico e massa corporea; divisione di una serie con due esercizi e
/// unione delle due parti. Le ripetizioni si ricalcolano dai campioni come nell'importazione dei grezzi; le serie importate
/// da riepilogo, che non hanno campioni, tengono le loro misure. I profili creati dalla sessione si ricalcolano (o si
/// eliminano, se non sono più calcolabili). Niente viene scritto finché non si chiama Applica.
/// </summary>
public sealed class CorrezioneSerie(Archivio archivio)
{
    private static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");

    /// <summary>Margine prima della ripetizione successiva a cui si tagliano i campioni: l'atleta lì è fermo.</summary>
    public const double MargineTaglioS = 0.2;

    public void Applica(AnteprimaCorrezione anteprima) => archivio.ApplicaCorrezione(anteprima.Correzione);

    public AnteprimaCorrezione Prepara(RichiestaCorrezione r, DateTime oggi)
    {
        ValidaCarico(r.CaricoKg);
        Archivio.ValidaMassa(r.MassaCorporeaKg);
        var c = new Contesto(archivio, archivio.LeggiSerie(r.SerieId, conCampioni: false).SessioneId);
        var esercizioNuovo = c.Esercizio(r.EsercizioId);
        var principale = c.Riepilogo(r.SerieId);
        bool cambiaMassa = Math.Abs(r.MassaCorporeaKg - c.Sessione.MassaCorporeaKg) > 1e-9;

        // serie da riscrivere: questa, le altre con lo stesso esercizio se richiesto, tutte se cambia la massa
        var nuove = new Dictionary<long, (long Esercizio, double Carico)> { [r.SerieId] = (r.EsercizioId, r.CaricoKg) };
        if (r.EsercizioAncheAlleAltre && r.EsercizioId != principale.EsercizioId)
            foreach (var altra in c.Serie.Where(s => s.EsercizioId == principale.EsercizioId && s.Id != r.SerieId))
                nuove[altra.Id] = (r.EsercizioId, altra.CaricoKg);
        if (cambiaMassa)
            foreach (var s in c.Serie) nuove.TryAdd(s.Id, (s.EsercizioId, s.CaricoKg));

        var cambiamenti = new List<string>();
        var avvisi = new List<string>();
        var riscritte = new List<SerieRiscritta>();
        var toccati = new HashSet<long>();
        foreach (var riepilogo in c.Serie.Where(s => nuove.ContainsKey(s.Id)))
        {
            var (idEsercizio, carico) = nuove[riepilogo.Id];
            var voci = new List<string>();
            if (idEsercizio != riepilogo.EsercizioId)
                voci.Add($"esercizio {riepilogo.NomeEsercizio} → {c.Esercizio(idEsercizio).Nome}");
            if (Math.Abs(carico - riepilogo.CaricoKg) > 1e-9) voci.Add($"carico {Kg(riepilogo.CaricoKg)} → {Kg(carico)}");
            if (cambiaMassa) voci.Add($"massa corporea {Kg(c.Sessione.MassaCorporeaKg)} → {Kg(r.MassaCorporeaKg)}");
            if (voci.Count == 0) continue;

            var serie = archivio.LeggiSerie(riepilogo.Id);
            var esercizio = c.Esercizio(idEsercizio);
            var (ripetizioni, riferimento, profiloId) = Rianalizza(c, serie, esercizio, carico, r.MassaCorporeaKg,
                serie.Campioni, serie.Ripetizioni, idEsercizio == serie.EsercizioId);
            riscritte.Add(new SerieRiscritta(serie.Id, idEsercizio, carico, riferimento, profiloId, ripetizioni,
                Nota: Nota(oggi, voci)));
            c.Dopo[serie.Id] = new SerieDopo(serie.Id, idEsercizio, carico, ripetizioni);
            toccati.Add(serie.EsercizioId);
            toccati.Add(idEsercizio);
            // la massa ha una riga sua, per tutta la sessione
            var vociSerie = voci.Where(v => !v.StartsWith("massa", StringComparison.Ordinal)).ToList();
            string conteggio = RipetizioniCambiate(serie.Ripetizioni.Count, ripetizioni.Count);
            if (vociSerie.Count > 0 || conteggio.Length > 0)
                cambiamenti.Add($"Serie {riepilogo.Ordine}: {string.Join(", ", vociSerie)}{conteggio}".Replace(":  (", ": ("));
            AvvisoRipetizioni(avvisi, $"Serie {riepilogo.Ordine}", serie.Ripetizioni, ripetizioni);
            if (serie.Campioni.Count > 0 && serie.Ripetizioni.Count != ripetizioni.Count)
                avvisi.Add($"Serie {riepilogo.Ordine}: ricalcolata con l'analisi di questa versione ha {Ripetizioni(ripetizioni.Count)} " +
                           $"invece di {serie.Ripetizioni.Count}. Succede con le serie salvate da versioni precedenti (ad esempio " +
                           "la salita iniziale oggi non conta): controlla la traccia dopo il salvataggio.");
        }
        if (riscritte.Count == 0) return new AnteprimaCorrezione(new CorrezioneArchivio(c.Sessione.Id), [], []);

        if (cambiaMassa)
            cambiamenti.Insert(0, $"Massa corporea della sessione: {Kg(c.Sessione.MassaCorporeaKg)} → {Kg(r.MassaCorporeaKg)}: " +
                                  "forze e potenze di tutte le serie si ricalcolano");
        var profili = RicalcolaProfili(c, cambiaMassa ? null : toccati, r.MassaCorporeaKg, cambiamenti, avvisi);
        return new AnteprimaCorrezione(new CorrezioneArchivio(c.Sessione.Id, cambiaMassa ? r.MassaCorporeaKg : null,
            riscritte, Profili: profili), cambiamenti, avvisi);
    }

    public AnteprimaCorrezione PreparaDivisione(long serieId, int dopoRipetizione, ParteDivisione prima,
        ParteDivisione seconda, DateTime oggi)
    {
        ValidaCarico(prima.CaricoKg);
        ValidaCarico(seconda.CaricoKg);
        var serie = archivio.LeggiSerie(serieId);
        int n = serie.Ripetizioni.Count;
        if (dopoRipetizione < 1 || dopoRipetizione >= n)
            throw new ArgumentException(n < 2
                ? "Per dividere una serie servono almeno due ripetizioni."
                : $"Si può dividere solo dopo una ripetizione tra la 1 e la {n - 1}.");
        var c = new Contesto(archivio, serie.SessioneId);
        double massa = c.Sessione.MassaCorporeaKg;
        var vecchie1 = serie.Ripetizioni.Take(dopoRipetizione).ToList();
        var vecchie2 = Rinumera(serie.Ripetizioni.Skip(dopoRipetizione));
        IReadOnlyList<Campione> campioni1 = [], campioni2 = [];
        if (serie.Campioni.Count > 0)
        {
            double taglio = TempoDelTaglio(serie.Ripetizioni, dopoRipetizione);
            campioni1 = serie.Campioni.Where(k => k.TempoS < taglio).ToList();
            campioni2 = serie.Campioni.Where(k => k.TempoS >= taglio).ToList();
        }

        var es1 = c.Esercizio(prima.EsercizioId);
        var es2 = c.Esercizio(seconda.EsercizioId);
        var (rip1, rif1, prof1) = Rianalizza(c, serie, es1, prima.CaricoKg, massa, campioni1, vecchie1, es1.Id == serie.EsercizioId);
        var (rip2, rif2, prof2) = Rianalizza(c, serie, es2, seconda.CaricoKg, massa, campioni2, vecchie2, es2.Id == serie.EsercizioId);
        if (rip1.Count == 0 || rip2.Count == 0)
            throw new ArgumentException("Il taglio lascia una parte senza ripetizioni: scegli un altro punto.");

        long gruppo = serie.DivisaDa ?? serie.Id;
        string data = oggi.ToString("dd/MM/yyyy", It);
        var riscritta = new SerieRiscritta(serie.Id, es1.Id, prima.CaricoKg, rif1, prof1, rip1,
            campioni1.Count > 0 ? campioni1 : null,
            $"{data}: divisa dopo la ripetizione {dopoRipetizione}; questa è la prima parte ({Descrivi(c, serie, es1, prima.CaricoKg)})",
            gruppo);
        var stato2 = serie.Stato;
        var aggiunta = new SerieAggiunta(new SerieDaSalvare(serie.SessioneId, es2.Id, seconda.CaricoKg, stato2, rif2,
                serie.SogliaUsata, serie.Metrica, campioni2, rip2, serie.Origine, serie.FileOrigine, null, prof2),
            serie.Ordine,
            $"{data}: seconda parte della serie {serie.Ordine}, divisa dopo la ripetizione {dopoRipetizione} " +
            $"({Descrivi(c, serie, es2, seconda.CaricoKg)})",
            gruppo);

        var cambiamenti = new List<string>
        {
            $"Serie {serie.Ordine} divisa dopo la ripetizione {dopoRipetizione}",
            $"Serie {serie.Ordine}: {es1.Nome}, {Kg(prima.CaricoKg)}, {Ripetizioni(rip1.Count)}",
            $"Serie {serie.Ordine + 1} (nuova): {es2.Nome}, {Kg(seconda.CaricoKg)}, {Ripetizioni(rip2.Count)}",
        };
        if (c.Serie.Any(s => s.Ordine > serie.Ordine)) cambiamenti.Add("Le serie successive scalano di un posto");
        var avvisi = new List<string>();
        if (serie.Campioni.Count > 0 && (rip1.Count != vecchie1.Count || rip2.Count != vecchie2.Count))
            avvisi.Add($"Rianalizzate da sole, le due parti danno {rip1.Count} e {rip2.Count} ripetizioni invece di " +
                       $"{vecchie1.Count} e {vecchie2.Count}: controlla le tracce dopo la divisione.");
        AvvisoRipetizioni(avvisi, "Prima parte", vecchie1, rip1);
        AvvisoRipetizioni(avvisi, "Seconda parte", vecchie2, rip2);
        avvisi.Add("La seconda parte è stata eseguita subito dopo la prima: tienine conto se la confronti con una serie fatta a parte.");

        c.Dopo[serie.Id] = new SerieDopo(serie.Id, es1.Id, prima.CaricoKg, rip1);
        c.Dopo[-1] = new SerieDopo(-1, es2.Id, seconda.CaricoKg, rip2);
        var profili = RicalcolaProfili(c, new HashSet<long> { serie.EsercizioId, es1.Id, es2.Id }, massa, cambiamenti, avvisi);
        return new AnteprimaCorrezione(new CorrezioneArchivio(serie.SessioneId, Riscritte: [riscritta], Aggiunta: aggiunta,
            Profili: profili), cambiamenti, avvisi);
    }

    /// <summary>La parte di una divisione da unire alla serie: quella subito dopo (o subito prima) con lo stesso DivisaDa.</summary>
    public static RiepilogoSerie? CompagnaDiUnione(IReadOnlyList<RiepilogoSerie> serie, long serieId)
    {
        var questa = serie.FirstOrDefault(s => s.Id == serieId);
        if (questa?.DivisaDa is not { } gruppo) return null;
        return serie.FirstOrDefault(s => s.Ordine == questa.Ordine + 1 && s.DivisaDa == gruppo)
               ?? serie.FirstOrDefault(s => s.Ordine == questa.Ordine - 1 && s.DivisaDa == gruppo);
    }

    public AnteprimaCorrezione PreparaUnione(long serieId, DateTime oggi)
    {
        var sessioneId = archivio.LeggiSerie(serieId, conCampioni: false).SessioneId;
        var c = new Contesto(archivio, sessioneId);
        var compagna = CompagnaDiUnione(c.Serie, serieId)
                       ?? throw new ArgumentException("Questa serie non è una parte di una divisione: non c'è niente da unire.");
        var questa = c.Riepilogo(serieId);
        var (r1, r2) = questa.Ordine < compagna.Ordine ? (questa, compagna) : (compagna, questa);
        var a = archivio.LeggiSerie(r1.Id);
        var b = archivio.LeggiSerie(r2.Id);
        IReadOnlyList<Campione> campioni = a.Campioni.Count > 0 && b.Campioni.Count > 0 ? [.. a.Campioni, .. b.Campioni] : [];
        var vecchie = Rinumera(a.Ripetizioni.Concat(b.Ripetizioni));
        var esercizio = c.Esercizio(a.EsercizioId);
        var (ripetizioni, riferimento, profiloId) = Rianalizza(c, a, esercizio, a.CaricoKg, c.Sessione.MassaCorporeaKg,
            campioni, vecchie, stessoEsercizio: true);
        var riscritta = new SerieRiscritta(a.Id, a.EsercizioId, a.CaricoKg, riferimento, profiloId, ripetizioni,
            campioni.Count > 0 ? campioni : null,
            $"{oggi.ToString("dd/MM/yyyy", It)}: unita alla serie che la seguiva ({r2.NomeEsercizio}, {Kg(r2.CaricoKg)})");

        var cambiamenti = new List<string>
        {
            $"Serie {r1.Ordine} e {r2.Ordine} unite in una: {esercizio.Nome}, {Kg(a.CaricoKg)}, {Ripetizioni(ripetizioni.Count)}",
        };
        if (c.Serie.Any(s => s.Ordine > r2.Ordine)) cambiamenti.Add("Le serie successive salgono di un posto");
        var avvisi = new List<string>();
        if (r1.EsercizioId != r2.EsercizioId || Math.Abs(r1.CaricoKg - r2.CaricoKg) > 1e-9)
            avvisi.Add($"La serie unita prende esercizio e carico della serie {r1.Ordine}: {r2.NomeEsercizio}, " +
                       $"{Kg(r2.CaricoKg)} della serie {r2.Ordine} non restano.");
        AvvisoRipetizioni(avvisi, $"Serie {r1.Ordine}", vecchie, ripetizioni);

        c.Dopo.Remove(r2.Id);
        c.Dopo[a.Id] = new SerieDopo(a.Id, a.EsercizioId, a.CaricoKg, ripetizioni);
        var profili = RicalcolaProfili(c, new HashSet<long> { r1.EsercizioId, r2.EsercizioId }, c.Sessione.MassaCorporeaKg,
            cambiamenti, avvisi);
        return new AnteprimaCorrezione(new CorrezioneArchivio(sessioneId, Riscritte: [riscritta], SerieTolta: r2.Id,
            Profili: profili), cambiamenti, avvisi);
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

    private static string Descrivi(Contesto c, SerieSalvata serie, Esercizio esercizio, double carico)
    {
        var voci = new List<string>();
        if (esercizio.Id != serie.EsercizioId) voci.Add($"esercizio {c.Esercizio(serie.EsercizioId).Nome} → {esercizio.Nome}");
        if (Math.Abs(carico - serie.CaricoKg) > 1e-9) voci.Add($"carico {Kg(serie.CaricoKg)} → {Kg(carico)}");
        return voci.Count == 0 ? $"{esercizio.Nome}, {Kg(carico)}" : string.Join(", ", voci);
    }

    private static string Nota(DateTime oggi, IEnumerable<string> voci) =>
        $"{oggi.ToString("dd/MM/yyyy", It)}: {string.Join(", ", voci)}";

    private static string RipetizioniCambiate(int prima, int dopo) =>
        prima == dopo ? "" : $" ({Ripetizioni(dopo)} invece di {prima})";

    private static void AvvisoRipetizioni(List<string> avvisi, string chi, IReadOnlyList<RipetizioneArchiviata> vecchie,
        IReadOnlyList<RipetizioneArchiviata> nuove)
    {
        if (vecchie.Any(v => v.Esclusa) && vecchie.Count != nuove.Count)
            avvisi.Add($"{chi}: il numero di ripetizioni cambia, quindi le esclusioni fatte prima sono state tolte.");
    }

    private static string Ripetizioni(int n) => n == 1 ? "1 ripetizione" : $"{n} ripetizioni";

    private static string Kg(double kg) => kg.ToString("0.#", It) + " kg";
}
