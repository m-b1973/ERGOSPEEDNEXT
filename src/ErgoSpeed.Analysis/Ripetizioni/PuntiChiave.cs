using ErgoSpeed.Analysis.Segnale;

namespace ErgoSpeed.Analysis.Ripetizioni;

public enum TipoPunto { InizioDiscesa, PuntoBasso, Inversione, InizioSalita, Picco, FineSpinta, FineSalita, PuntoAlto, Atterraggio, FineAmmortizzazione, FineRipetizione }

/// <summary>Un istante notevole della ripetizione, letto sul segnale a 10 Hz. Posizione e velocità sono quelle del filo.</summary>
public sealed record PuntoChiave(TipoPunto Tipo, string Nome, double TempoS, double PosizioneMm, double VelocitaMs);

/// <summary>
/// I punti da segnare sui grafici di una ripetizione. Vengono dalle misure salvate, non da un nuovo rilevamento, così tabelle
/// e grafico dicono la stessa cosa.
/// </summary>
public static class PuntiChiave
{
    /// <summary>Allo stacco si va ancora veloci; una salita normale finisce a 0,05 m/s.</summary>
    private const double VelocitaStaccoMs = 0.5;

    /// <summary>In ordine di tempo; mancano quelli delle fasi che la ripetizione non ha. Vuoto senza segnale.</summary>
    public static IReadOnlyList<PuntoChiave> Di(SegnaleFiltrato s, Ripetizione r, bool concentricaVersoAlto)
    {
        var punti = new List<PuntoChiave>();
        double alto = concentricaVersoAlto ? 1 : -1;
        void Aggiungi(TipoPunto tipo, string nome, int i) =>
            punti.Add(new PuntoChiave(tipo, nome, s.Tempo(i), s.PosizioneM[i] * 1000, s.VelocitaMs[i]));

        var salita = r.Concentrica;
        if (Indice(s, salita.InizioS) is not { } inizio || Indice(s, salita.InizioS + salita.DurataS) is not { } fine) return punti;

        if (r.Eccentrica is { } discesa && Indice(s, discesa.InizioS) is { } inizioDiscesa)
        {
            Aggiungi(TipoPunto.InizioDiscesa, "Inizio discesa", inizioDiscesa);
            if (inizioDiscesa < inizio)
            {
                Aggiungi(TipoPunto.PuntoBasso, "Punto più basso", PuntoBasso(s, inizioDiscesa, inizio, alto));
                if (Indice(s, salita.InizioS - r.AnticipoInversioneS) is { } inversione)
                    Aggiungi(TipoPunto.Inversione, "Inversione", inversione);
            }
        }
        Aggiungi(TipoPunto.InizioSalita, "Inizio salita (0,05 m/s)", inizio);
        if (Indice(s, salita.InizioS + salita.TempoAlPiccoS) is { } picco) Aggiungi(TipoPunto.Picco, "Picco di velocità", picco);
        if (Indice(s, salita.InizioS + r.Propulsiva.DurataPropulsivaS) is { } spinta) Aggiungi(TipoPunto.FineSpinta, "Fine spinta", spinta);
        Aggiungi(TipoPunto.FineSalita, s.VelocitaMs[fine] * alto >= VelocitaStaccoMs ? "Fine salita (stacco)" : "Fine salita", fine);

        // come ConcentricoOltreInizialeMm: nei salti la salita è finita allo stacco, ma si sale ancora
        double soglia = new ParametriRilevamento().SogliaVelocitaMs;
        int cima = fine;
        while (cima + 1 < s.Lunghezza && s.VelocitaMs[cima + 1] * alto >= soglia) cima++;
        Aggiungi(TipoPunto.PuntoAlto, "Punto più alto", cima);
        if (Salto.FinisceInVolo(r)
            && DopoIlVolo(s, cima, s.PosizioneM[cima] * alto - r.ConcentricoOltreInizialeMm / 1000, alto) is { } volo)
        {
            Aggiungi(TipoPunto.Atterraggio, "Atterraggio", volo.Atterraggio);
            if (volo.Fondo is { } fondo) Aggiungi(TipoPunto.FineAmmortizzazione, "Fine ammortizzazione", fondo);
            if (volo.InPiedi is { } inPiedi) Aggiungi(TipoPunto.FineRipetizione, "Fine ripetizione", inPiedi);
        }
        // OrderBy è stabile: a pari istante resta l'ordine del movimento
        return punti.OrderBy(p => p.TempoS).ToList();
    }

    /// <summary>Fermi per più di così vicino all'altezza di partenza, l'atterraggio è finito: la discesa dopo è un altro movimento.</summary>
    private const double SostaFinaleS = 0.5;
    /// <summary>Più in basso di così rispetto alla partenza ci si deve ancora rialzare.</summary>
    private const double ViciniAllaPartenzaM = 0.1;

    /// <summary>
    /// Dal punto più alto del volo: l'atterraggio (massima velocità in discesa: da lì i piedi frenano), il punto più basso
    /// dell'ammortizzazione e quando ci si è rialzati. Se la risalita è un altro salto c'è solo l'atterraggio: il resto è già
    /// la ripetizione dopo. null se la serie finisce prima. L'altezza di partenza è in metri, verso l'alto.
    /// </summary>
    private static (int Atterraggio, int? Fondo, int? InPiedi)? DopoIlVolo(SegnaleFiltrato s, int cima, double partenzaM, double alto)
    {
        double soglia = new ParametriRilevamento().SogliaVelocitaMs;
        int sosta = (int)Math.Round(SostaFinaleS * s.Fs), n = s.Lunghezza;
        double V(int k) => s.VelocitaMs[k] * alto;
        bool InBasso(int k) => s.PosizioneM[k] * alto < partenzaM - ViciniAllaPartenzaM;

        int i = cima + 1;
        while (i < n && V(i) > -soglia) i++;
        int fermo = 0;
        for (; i < n && V(i) < soglia; i++)
        {
            fermo = V(i) > -soglia ? fermo + 1 : 0;
            if (fermo >= sosta && !InBasso(i)) break;
        }
        if (i >= n && fermo == 0) return null;
        int arrivo = Math.Min(i, n - 1), fondo = PuntoBasso(s, cima, arrivo, alto), atterraggio = cima;
        for (int k = cima; k <= fondo; k++)
            if (V(k) < V(atterraggio)) atterraggio = k;
        if (i >= n) return (atterraggio, fondo, null);
        if (V(i) < soglia) return (atterraggio, fondo, fondo); // atterrato a gambe tese: non c'è da rialzarsi

        // una pausa a metà risalita non la chiude; tornare giù sì
        int inPiedi = i;
        for (; i < n && V(i) > -soglia; i++)
        {
            if (V(i) >= soglia) inPiedi = i;
            else if (!InBasso(i)) break;
        }
        return s.PosizioneM[inPiedi] * alto - partenzaM >= Salto.AltezzaMinimaMm / 1000
            ? (atterraggio, null, null)
            : (atterraggio, fondo, inPiedi);
    }

    /// <summary>
    /// Posizione del filo (mm) da cui parte la serie, ricavata dalla profondità salvata: vale anche per le ripetizioni dopo la
    /// prima. NaN negli esercizi che iniziano in salita.
    /// </summary>
    public static double PosizioneInizialeMm(SegnaleFiltrato s, Ripetizione r, bool concentricaVersoAlto)
    {
        if (!double.IsFinite(r.EccentricoDaInizialeMm) || r.Eccentrica is not { } discesa
            || Indice(s, discesa.InizioS) is not { } da || Indice(s, r.Concentrica.InizioS) is not { } a || da >= a) return double.NaN;
        double alto = concentricaVersoAlto ? 1 : -1;
        return s.PosizioneM[PuntoBasso(s, da, a, alto)] * 1000 + r.EccentricoDaInizialeMm * alto;
    }

    /// <summary>
    /// Posizione del filo (mm) da cui contare le altre: quella iniziale della serie, anche se la ripetizione scelta non ha la
    /// discesa ma un'altra sì; negli esercizi che iniziano in salita, dove la salita scelta comincia.
    /// </summary>
    public static (double Mm, bool Iniziale) Zero(SegnaleFiltrato s, IReadOnlyList<Ripetizione> ripetizioni, int indice, bool concentricaVersoAlto)
    {
        foreach (var r in ripetizioni.Skip(indice).Concat(ripetizioni.Take(indice)))
            if (PosizioneInizialeMm(s, r, concentricaVersoAlto) is var mm && double.IsFinite(mm)) return (mm, true);
        return (Indice(s, ripetizioni[indice].Concentrica.InizioS) is { } i ? s.PosizioneM[i] * 1000 : 0, false);
    }

    /// <summary>
    /// Secondi da togliere ai tempi della seconda ripetizione perché il punto scelto cada nello stesso istante della prima. Se
    /// una delle due non ha quel punto (per esempio senza discesa) si allinea l'inizio della salita. 0 senza punti.
    /// </summary>
    public static double Scarto(IReadOnlyList<PuntoChiave> prima, IReadOnlyList<PuntoChiave> seconda, TipoPunto punto)
    {
        foreach (var tipo in new[] { punto, TipoPunto.InizioSalita })
            if (prima.FirstOrDefault(p => p.Tipo == tipo) is { } a && seconda.FirstOrDefault(p => p.Tipo == tipo) is { } b)
                return b.TempoS - a.TempoS;
        return 0;
    }

    private static int PuntoBasso(SegnaleFiltrato s, int da, int a, double alto)
    {
        int fondo = da;
        for (int i = da; i <= a; i++)
            if (s.PosizioneM[i] * alto < s.PosizioneM[fondo] * alto) fondo = i;
        return fondo;
    }

    private static int? Indice(SegnaleFiltrato s, double tempoS)
    {
        if (!double.IsFinite(tempoS)) return null;
        int i = (int)Math.Round((tempoS - s.T0) * s.Fs);
        return i >= 0 && i < s.Lunghezza ? i : null;
    }
}
