using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Analysis.Profili;

public enum TipoRiferimento { Profilo, Serie }

public enum ColoreZona { Verde, Giallo, Rosso }

/// <summary>Soglia e margine come frazioni (0,10 = 10%).</summary>
public sealed record ImpostazioniPerdita(double Soglia = 0.10, double MargineGiallo = 0.03, double R2Minimo = 0.9);

public sealed record EsitoPerdita(double RiferimentoMs, TipoRiferimento Tipo, double Perdita, ColoreZona Colore);

public static class PerditaVelocita
{
    public static bool ProfiloUtilizzabile(ProfiloCaricoVelocita? profilo, double caricoKg, MetricaPrincipale metrica, double r2Minimo) =>
        profilo is not null && profilo.Metrica == metrica && profilo.R2 >= r2Minimo && profilo.Contiene(caricoKg);

    public static EsitoPerdita Valuta(IReadOnlyList<double> valoriSerie, ProfiloCaricoVelocita? profilo, double caricoKg,
        MetricaPrincipale metrica, ImpostazioniPerdita impostazioni, (double MinMs, double MaxMs)? zonaObiettivo = null)
    {
        if (valoriSerie.Count == 0) throw new ArgumentException("Nessuna ripetizione da valutare.", nameof(valoriSerie));

        double attuale = valoriSerie[^1];
        double riferimento;
        TipoRiferimento tipo;
        if (ProfiloUtilizzabile(profilo, caricoKg, metrica, impostazioni.R2Minimo))
        {
            riferimento = profilo!.VelocitaPrevista(caricoKg);
            tipo = TipoRiferimento.Profilo;
        }
        else
        {
            riferimento = valoriSerie.Max();
            tipo = TipoRiferimento.Serie;
        }

        double perdita = riferimento > 0 ? (riferimento - attuale) / riferimento : 0;
        bool fuoriZona = zonaObiettivo is { } z && (attuale < z.MinMs || attuale > z.MaxMs);
        var colore = perdita >= impostazioni.Soglia ? ColoreZona.Rosso
            : perdita >= impostazioni.Soglia - impostazioni.MargineGiallo || fuoriZona ? ColoreZona.Giallo
            : ColoreZona.Verde;

        return new EsitoPerdita(riferimento, tipo, perdita, colore);
    }
}
