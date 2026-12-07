namespace ErgoSpeed.Live;

/// <summary>Opzioni della riga di comando: --simulatore &lt;file&gt; [--velocita &lt;fattore&gt;] (specifica §5.3).</summary>
public sealed record OpzioniAvvio(string? FileSimulatore, double Velocita)
{
    public static OpzioniAvvio Leggi(IReadOnlyList<string> argomenti)
    {
        string? file = null;
        double velocita = 1;
        for (int i = 0; i < argomenti.Count; i++)
        {
            if (argomenti[i] == "--simulatore" && i + 1 < argomenti.Count)
            {
                file = argomenti[++i];
            }
            else if (argomenti[i] == "--velocita" && i + 1 < argomenti.Count)
            {
                if (Numeri.ProvaLeggi(argomenti[++i], out double v) && v > 0) velocita = v;
            }
        }
        return new OpzioniAvvio(file, velocita);
    }
}
