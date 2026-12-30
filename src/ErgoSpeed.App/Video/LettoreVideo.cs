using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ErgoSpeed.Analysis.Video;

namespace ErgoSpeed.App.Video;

/// <summary>
/// Lettore di un video. Un thread decodifica in anticipo e prepara le immagini; a ogni aggiornamento dello schermo la vista chiama
/// <see cref="Aggiorna"/>, che mostra l'immagine giusta e ne dà l'istante vero. MediaElement non bastava: dopo un salto poteva restare
/// fermo per secondi dichiarando intanto un'altra posizione.
/// </summary>
internal sealed class LettoreVideo : IDisposable
{
    private const long MemoriaMassima = 60_000_000;

    private sealed class Immagine(FormatoImmagine formato)
    {
        public readonly FormatoImmagine Formato = formato;
        public readonly byte[] Bgra = new byte[formato.Larghezza * formato.Altezza * 4];
        public double TempoS;
    }

    private readonly string _percorso;
    private readonly double _fotogrammaS;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly Thread _thread;
    private readonly OrologioVideo _orologio = new();

    // ---- condivisi tra i due thread, sotto _blocco
    private readonly object _blocco = new();
    private readonly Queue<Immagine> _pronte = new();
    private readonly Stack<Immagine> _libere = new();
    private Immagine? _daMostrare;
    private double? _salto;
    private int _passi;
    private bool _corsa, _finito;
    private volatile bool _chiudi;
    private double _velocita = 1;
    private int _giro; // cambia a ogni comando che interrompe la riproduzione in corso

    // ---- solo del thread di decodifica: fotogrammi consecutivi fino all'ultimo letto, e quale si sta guardando
    private readonly List<Immagine> _recenti = [];
    private int _attuale = -1;
    private bool _annunciato;

    public LettoreVideo(string percorso, double fotogrammiAlSecondo)
    {
        (_percorso, _fotogrammaS) = (percorso, 1 / fotogrammiAlSecondo);
        _thread = new Thread(Lavora) { IsBackground = true, Name = "Decodifica video" };
        _thread.Start();
    }

    public event EventHandler? Aperto;
    public event EventHandler? Fallito;
    public event EventHandler? ImmagineCambiata;

    public WriteableBitmap? Bitmap { get; private set; }
    public double DurataS { get; private set; }
    public bool InCorsa { get; private set; }

    /// <summary>La riproduzione è arrivata in fondo e da allora non ci si è spostati.</summary>
    public bool Finito { get; private set; }

    /// <summary>Istante del fotogramma sullo schermo.</summary>
    public double MostratoS { get; private set; }

    public double Velocita
    {
        set
        {
            lock (_blocco) _velocita = value;
            _orologio.Velocita = value;
            // le immagini già preparate erano scelte per l'altra velocità
            if (!InCorsa) return;
            Pausa();
            Avvia();
        }
    }

    /// <summary>Mostra il fotogramma più vicino a quell'istante. Durante un trascinamento conta solo l'ultima richiesta.</summary>
    public void Vai(double tempoS)
    {
        Finito = false;
        lock (_blocco)
        {
            _salto = tempoS + _fotogrammaS / 2;
            _passi = 0;
            Interrompi();
        }
    }

    /// <summary>Avanti o indietro di qualche fotogramma da quello mostrato.</summary>
    public void Passo(int fotogrammi)
    {
        Finito = false;
        lock (_blocco)
        {
            _passi += fotogrammi;
            Interrompi();
        }
    }

    public void Avvia()
    {
        if (InCorsa) return;
        InCorsa = true;
        Finito = false;
        _orologio.Parti(MostratoS);
        lock (_blocco)
        {
            _corsa = true;
            Interrompi();
        }
    }

    public void Pausa()
    {
        if (!InCorsa) return;
        InCorsa = false;
        // il decodificatore è più avanti: torna al fotogramma mostrato, pronto per i passi singoli
        lock (_blocco)
        {
            _corsa = false;
            _salto ??= MostratoS + _fotogrammaS / 4;
            Interrompi();
        }
    }

    private void Interrompi()
    {
        _giro++;
        _finito = false;
        while (_pronte.TryDequeue(out var i)) _libere.Push(i);
        Monitor.PulseAll(_blocco);
    }

    /// <summary>A ogni aggiornamento dello schermo; true se l'immagine è cambiata.</summary>
    public bool Aggiorna(double schermoS)
    {
        Immagine? nuova = null;
        lock (_blocco)
        {
            if (_daMostrare is { } ferma)
            {
                Disegna(ferma); // sotto il blocco: il thread potrebbe riusarla
                _daMostrare = null;
                if (InCorsa) _orologio.Parti(MostratoS);
                return true;
            }
            if (!InCorsa || _salto is not null) return false;
            double t = _orologio.Avanza(schermoS);
            while (_pronte.TryPeek(out var i) && i.TempoS <= t + 1e-4)
            {
                if (nuova is not null) _libere.Push(nuova);
                nuova = _pronte.Dequeue();
            }
            if (_pronte.Count == 0)
            {
                if (_finito) Finito = nuova is null;
                else _orologio.Aspetta(nuova?.TempoS ?? MostratoS);
            }
            Monitor.PulseAll(_blocco);
        }
        if (nuova is null) return false;
        Disegna(nuova);
        lock (_blocco) _libere.Push(nuova);
        return true;
    }

    private void Disegna(Immagine i)
    {
        var f = i.Formato;
        if (Bitmap is null || Bitmap.PixelWidth != f.Larghezza || Bitmap.PixelHeight != f.Altezza)
        {
            Bitmap = new WriteableBitmap(f.Larghezza, f.Altezza, 96 / f.RapportoPixel, 96, PixelFormats.Bgr32, null);
            ImmagineCambiata?.Invoke(this, EventArgs.Empty);
        }
        Bitmap.WritePixels(new Int32Rect(0, 0, f.Larghezza, f.Altezza), i.Bgra, f.Larghezza * 4, 0);
        MostratoS = i.TempoS;
    }

    /// <summary>Ferma la decodifica e lascia libero il file.</summary>
    public void Dispose()
    {
        lock (_blocco)
        {
            _chiudi = true;
            Interrompi();
        }
        _thread.Join(TimeSpan.FromSeconds(2));
    }

    // ---- thread di decodifica

    private void Lavora()
    {
        try
        {
            try
            {
                Decodifica(conScheda: true);
            }
            catch (Exception e) when (Prevista(e) && !_chiudi)
            {
                // scheda grafica assente o in errore: si riparte da dov'era, con il solo processore
                _recenti.Clear();
                _attuale = -1;
                lock (_blocco)
                {
                    Interrompi();
                    if (_annunciato) _salto ??= MostratoS + _fotogrammaS / 4;
                }
                Decodifica(conScheda: false);
            }
        }
        catch (Exception e) when (Prevista(e))
        {
            _dispatcher.BeginInvoke(() =>
            {
                if (!_chiudi) Fallito?.Invoke(this, EventArgs.Empty);
            });
        }
    }

    private static bool Prevista(Exception e) => e is COMException or DllNotFoundException or EntryPointNotFoundException or ArgumentException
        or System.IO.IOException or UnauthorizedAccessException or InvalidCastException or NotImplementedException;

    private void Decodifica(bool conScheda)
    {
        using var lettura = new LetturaVideo(_percorso, conScheda);
        if (!_annunciato)
        {
            _annunciato = true;
            double durata = lettura.DurataS;
            _dispatcher.BeginInvoke(() =>
            {
                DurataS = durata;
                if (!_chiudi) Aperto?.Invoke(this, EventArgs.Empty);
            });
        }
        while (true)
        {
            double? salto;
            int passi, giro;
            double velocita;
            lock (_blocco)
            {
                while (!_chiudi && _salto is null && _passi == 0 && (!_corsa || _finito)) Monitor.Wait(_blocco);
                if (_chiudi) return;
                (salto, passi, giro, velocita) = (_salto, _passi, _giro, _velocita);
                // il salto resta segnato finché non è finito: la riproduzione parte solo da lì
                if (salto is null) _passi = 0;
            }
            if (salto is { } t)
            {
                Cerca(lettura, t, Math.Max(0.03, 1.5 * _fotogrammaS));
                Mostra();
                lock (_blocco)
                    if (_salto == t) _salto = null;
            }
            else if (passi != 0)
            {
                for (; passi > 0; passi--) Successivo(lettura);
                for (; passi < 0; passi++) Precedente(lettura);
                Mostra();
            }
            else Riproduci(lettura, giro, velocita);
        }
    }

    private void Mostra()
    {
        lock (_blocco)
            if (_attuale >= 0) _daMostrare = _recenti[_attuale];
    }

    private static int Capienza(FormatoImmagine f) => (int)Math.Clamp(MemoriaMassima / (4L * f.Larghezza * f.Altezza), 4, 24);

    private Immagine Prepara(LetturaVideo lettura)
    {
        var f = lettura.Formato;
        Immagine? i = null;
        lock (_blocco)
            while (_libere.TryPop(out i) && i.Formato != f) { }
        i ??= new Immagine(f);
        lettura.Copia(i.Bgra);
        i.TempoS = lettura.TempoS;
        return i;
    }

    /// <summary>Sotto il blocco. Quella in attesa di essere mostrata non si riusa.</summary>
    private void Libera(Immagine i)
    {
        if (i != _daMostrare) _libere.Push(i);
    }

    private void Ricorda(LetturaVideo lettura)
    {
        _recenti.Add(Prepara(lettura));
        if (_recenti.Count <= Capienza(lettura.Formato)) return;
        lock (_blocco) Libera(_recenti[0]);
        _recenti.RemoveAt(0);
        _attuale--;
    }

    /// <summary>
    /// Trova l'ultimo fotogramma non oltre l'istante. La decodifica parte dal fotogramma chiave precedente; si convertono solo quelli
    /// degli ultimi <paramref name="primaS"/> secondi, che poi servono anche per tornare indietro.
    /// </summary>
    private void Cerca(LetturaVideo lettura, double tempoS, double primaS)
    {
        while (true)
        {
            lock (_blocco) _recenti.ForEach(Libera);
            _recenti.Clear();
            _attuale = -1;
            lettura.VaiPrimaDi(Math.Max(0, tempoS - primaS));
            while (!_chiudi && lettura.Avanti())
            {
                if (lettura.TempoS < tempoS - primaS) continue;
                Ricorda(lettura);
                if (lettura.TempoS > tempoS) break;
                _attuale = _recenti.Count - 1;
            }
            if (_chiudi || _attuale >= 0) return;
            if (primaS > tempoS) break;
            // nessuno così vicino: mancano fotogrammi, oppure le immagini finiscono prima dell'audio
            primaS *= 8;
        }
        if (_recenti.Count > 0) _attuale = 0;
    }

    private void Successivo(LetturaVideo lettura)
    {
        if (_attuale == _recenti.Count - 1)
        {
            if (!lettura.Avanti()) return;
            Ricorda(lettura);
        }
        _attuale++;
    }

    private void Precedente(LetturaVideo lettura)
    {
        if (_attuale < 0) return;
        if (_attuale > 0)
        {
            _attuale--;
            return;
        }
        double prima = _recenti[0].TempoS - 1e-4;
        if (prima <= 0) return;
        Cerca(lettura, prima, Math.Max(0.03, _fotogrammaS * Capienza(lettura.Formato) / 2));
    }

    private void Riproduci(LetturaVideo lettura, int giro, double velocita)
    {
        var scelta = new SceltaFotogrammi(velocita);
        lock (_blocco)
        {
            // quelle già lette dopo il fotogramma mostrato
            for (int i = 0; i < _recenti.Count; i++)
                if (i <= _attuale || !scelta.Serve(_recenti[i].TempoS)) Libera(_recenti[i]);
                else if (_giro == giro) _pronte.Enqueue(_recenti[i]);
            _recenti.Clear();
            _attuale = -1;
        }
        int capienza = Capienza(lettura.Formato);
        while (true)
        {
            lock (_blocco)
            {
                while (_giro == giro && _pronte.Count >= capienza) Monitor.Wait(_blocco);
                if (_giro != giro) return;
            }
            if (!lettura.Avanti())
            {
                lock (_blocco)
                    if (_giro == giro) _finito = true;
                return;
            }
            if (!scelta.Serve(lettura.TempoS)) continue;
            var i = Prepara(lettura);
            lock (_blocco)
            {
                if (_giro == giro) _pronte.Enqueue(i);
                else _libere.Push(i);
            }
        }
    }
}
