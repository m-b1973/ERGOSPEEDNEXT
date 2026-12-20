namespace ErgoSpeed.Analysis.Metriche;

/// <summary>
/// Un esempio di calcolo per metrica, con gli stessi numeri dei grafici della Guida (squat con salto senza carico, atleta di
/// 77 kg). Se si rifanno i grafici vanno aggiornati insieme.
/// </summary>
internal static class EsempiGuida
{
    public static IReadOnlyDictionary<string, string> Testi { get; } = new Dictionary<string, string>
    {
        ["base_massa"] = "Atleta di 77 kg senza carico, quota 1: massa 77 kg, peso 77 × 9,81 = 755 N.",
        ["v_media"] = "Salita di 329 mm in 0,345 s = 0,95 m/s.",
        ["v_media_ecc"] = "Discesa di 243 mm in 1,612 s = 0,15 m/s.",
        ["v_picco"] = "2,09 m/s.",
        ["v_picco_ecc"] = "0,21 m/s.",
        ["tempo_picco_v"] = "0,31 s dopo l'inizio della salita, poco prima dello stacco.",
        ["spazio_picco_v"] = "261 mm su 329 della salita.",
        ["spazio_picco_v_ecc"] = "107 mm su 254 della discesa.",
        ["forza_max"] = "77 kg × (14,41 + 9,81) = 1865 N, 2,5 volte il peso.",
        ["forza_max_ecc"] = "Discesa dopo un salto: 1820 N, 2,4 volte il peso.",
        ["potenza_max"] = "1763 N × 1,791 m/s = 3157 W.",
        ["potenza_max_ecc"] = "Discesa dopo un salto: 1732 N × 1,56 m/s = 2702 W.",
        ["mpv"] = "329 mm ÷ 0,345 s = 0,95 m/s, dall'inizio della salita allo stacco.",
        ["percentuale_propulsiva"] = "0,345 ÷ 0,345 s × 100 = 100%: nei salti la salita finisce allo stacco.",
        ["potenza_media_spinta"] = "Media della potenza in 0,345 s = 1119 W.",
        ["ampiezza"] = "329 mm, dall'inizio della salita allo stacco.",
        ["da_iniziale_ecc"] = "254 mm, dalla posizione in piedi al punto più basso.",
        ["ampiezza_ecc"] = "254 mm: è la prima ripetizione, quindi uguale a quello dalla posizione iniziale.",
        ["parziale_ecc"] = "254 − 254 = 0 mm: la discesa comincia dalla posizione iniziale.",
        ["oltre_iniziale"] = "222 mm nel punto più alto del volo.",
        ["durata"] = "0,345 s fino allo stacco; il volo non conta.",
        ["durata_ecc"] = "1,612 s.",
        ["rapporto_ecc_conc"] = "1,612 ÷ 0,345 = 4,7.",
        ["pausa"] = "serie del 20/12: squat continuo 0,088 s, salto 0,047 s; con una sosta vera in fondo 0,19 s.",
        ["tempo_sotto_tensione"] = "1,612 + 0,568 + 0,345 = 2,525 s.",
        ["perdita"] = "Ripetizione 3: (0,954 − 0,871) ÷ 0,954 × 100 = 8,7%.",
        ["forza_max_kg"] = "1865 N ÷ 77 kg = 24,2 N/kg.",
        ["potenza_max_kg"] = "3157 W ÷ 77 kg = 41,0 W/kg.",
    };
}
