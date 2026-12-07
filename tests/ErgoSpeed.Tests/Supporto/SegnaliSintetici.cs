using ErgoSpeed.Analysis;

namespace ErgoSpeed.Tests.Supporto;

public static class SegnaliSintetici
{
    /// <summary>
    /// Emula il sensore: un campione per ogni millimetro di variazione e, da fermo,
    /// un campione periodico ogni 0,22 s. Il tempo avanza a passi di 0,1 ms.
    /// </summary>
    public static List<Campione> DaFunzione(Func<double, double> posizioneMm, double durataS,
        double passoS = 0.0001, double periodoFermoS = 0.22)
    {
        double ultimo = Math.Round(posizioneMm(0));
        double ultimoTempo = 0;
        var campioni = new List<Campione> { new(0, ultimo) };
        int passi = (int)(durataS / passoS);
        for (int i = 1; i <= passi; i++)
        {
            double t = i * passoS;
            double pos = Math.Round(posizioneMm(t));
            if (pos != ultimo || t - ultimoTempo >= periodoFermoS)
            {
                campioni.Add(new Campione(t, pos));
                ultimo = pos;
                ultimoTempo = t;
            }
        }
        return campioni;
    }
}

/// <summary>Traiettoria a tratti: pause e spostamenti a mezzo coseno (velocità nulla agli estremi).</summary>
public sealed class Traiettoria
{
    private readonly List<(double T0, double T1, double P0, double P1)> _tratti = [];
    private double _tempo;
    private double _posizione;

    public Traiettoria(double posizioneInizialeMm) => _posizione = posizioneInizialeMm;

    public double Durata => _tempo;

    public Traiettoria Fermo(double durataS) => VaiA(_posizione, durataS);

    public Traiettoria VaiA(double posizioneMm, double durataS)
    {
        _tratti.Add((_tempo, _tempo + durataS, _posizione, posizioneMm));
        _tempo += durataS;
        _posizione = posizioneMm;
        return this;
    }

    public double Posizione(double t)
    {
        foreach (var (t0, t1, p0, p1) in _tratti)
        {
            if (t <= t1)
            {
                double u = (t - t0) / (t1 - t0);
                return p0 + (p1 - p0) * (1 - Math.Cos(Math.PI * u)) / 2;
            }
        }
        return _posizione;
    }

    public List<Campione> Campioni() => SegnaliSintetici.DaFunzione(Posizione, Durata);

    /// <summary>
    /// Squat da 700 mm: 0,5 s fermo, poi per ogni ripetizione discesa a 100 mm in 0,8 s, pausa 0,3 s,
    /// salita a 700 mm in 0,6 s, pausa 0,5 s. Alla fine un tremolio di 5 mm e 0,2 s e 0,3 s di fermo.
    /// La salita della ripetizione k (da 0) va da 1,6 + 2,2k a 2,2 + 2,2k secondi.
    /// </summary>
    public static Traiettoria Squat(int ripetizioni)
    {
        var traiettoria = new Traiettoria(700).Fermo(0.5);
        for (int k = 0; k < ripetizioni; k++)
            traiettoria.VaiA(100, 0.8).Fermo(0.3).VaiA(700, 0.6).Fermo(0.5);
        return traiettoria.VaiA(705, 0.1).VaiA(700, 0.1).Fermo(0.3);
    }
}
