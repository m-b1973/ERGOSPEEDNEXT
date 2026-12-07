using ErgoSpeed.Device.Diagnostica;
using ErgoSpeed.Device.Usb;

namespace ErgoSpeed.Tests.Supporto;

/// <summary>
/// Si comporta come il sensore: a $D risponde con l'identificazione, dopo $F emette FlussoDopoAvvio.
/// Un elemento null in FlussoDopoAvvio simula lo scollegamento del cavo.
/// </summary>
public sealed class CanaleFinto : ICanaleHid
{
    private readonly object _lock = new();
    private readonly Queue<byte[]?> _inArrivo = new();
    private readonly List<byte[]> _scritti = [];
    private bool _scollegato;

    public List<byte[]?> FlussoDopoAvvio { get; init; } = [];
    public bool Smaltito { get; private set; }

    /// <summary>Se impostata, viene lanciata alla scrittura di $F (es. TimeoutException di HidSharp).</summary>
    public Exception? EccezioneSuAvvio { get; init; }

    /// <summary>Messo a false simula lo scollegamento "silenzioso" di Windows: le letture scadono senza errori.</summary>
    public bool Collegato { get; set; } = true;

    public bool Presente() => Collegato;

    /// <summary>Come il sensore vero: dopo $T manda un ultimo report di dati.</summary>
    public bool UltimoReportDopoStop { get; init; }

    public IReadOnlyList<string> Comandi()
    {
        lock (_lock) return _scritti.Select(r => "$" + (char)r[2]).ToList();
    }

    public void Scrivi(byte[] report)
    {
        lock (_lock)
        {
            if (_scollegato) throw new IOException("Dispositivo scollegato.");
            if (report[2] == 'F' && EccezioneSuAvvio is not null) throw EccezioneSuAvvio;
            _scritti.Add(report);
            if (report[2] == 'T' && UltimoReportDopoStop) _inArrivo.Enqueue(ReportReali.Dati1);
            if (report[2] == 'D') _inArrivo.Enqueue(ReportReali.RispostaIdentificazioneConResidui);
            if (report[2] == 'F') foreach (var r in FlussoDopoAvvio) _inArrivo.Enqueue(r);
        }
    }

    public byte[]? Leggi(int timeoutMs)
    {
        if (!Collegato)
        {
            Thread.Sleep(Math.Min(timeoutMs, 5));
            return null;
        }
        lock (_lock)
        {
            if (_scollegato) throw new IOException("Dispositivo scollegato.");
            if (_inArrivo.Count > 0)
            {
                var report = _inArrivo.Dequeue();
                if (report is null)
                {
                    _scollegato = true;
                    throw new IOException("Dispositivo scollegato.");
                }
                return report;
            }
        }
        Thread.Sleep(Math.Min(timeoutMs, 5));
        return null;
    }

    public void Dispose() => Smaltito = true;
}

/// <summary>Restituisce in ordine i canali indicati (null = sensore assente); finiti quelli, null.</summary>
public sealed class FornitoreFinto(params ICanaleHid?[] sequenza) : IFornitoreCanale
{
    private int _prossimo;

    public int Tentativi => Volatile.Read(ref _prossimo);

    public ICanaleHid? TryApri()
    {
        int i = Interlocked.Increment(ref _prossimo) - 1;
        return i < sequenza.Length ? sequenza[i] : null;
    }
}

public sealed class LogInMemoria : ILogDiagnostica
{
    private readonly List<string> _righe = [];

    public IReadOnlyList<string> Righe
    {
        get { lock (_righe) return _righe.ToList(); }
    }

    public void Scrivi(string messaggio)
    {
        lock (_righe) _righe.Add(messaggio);
    }
}
