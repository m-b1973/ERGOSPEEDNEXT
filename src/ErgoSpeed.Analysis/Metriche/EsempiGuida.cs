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
        ["tempo_picco_v_ecc"] = "0,70 s dopo l'inizio della discesa.",
        ["spazio_picco_v"] = "261 mm su 329 della salita.",
        ["spazio_picco_v_ecc"] = "107 mm su 254 della discesa.",
        ["acc_max_ecc"] = "0,47 m/s²: il carico è accompagnato, non lasciato cadere.",
        ["tempo_acc_max_ecc"] = "0,33 s dopo l'inizio della discesa.",
        ["spazio_acc_max_ecc"] = "35 mm dall'inizio della discesa.",
        ["forza_max"] = "77 kg × (14,41 + 9,81) = 1865 N, 2,5 volte il peso.",
        ["forza_max_ecc"] = "Discesa dopo un salto: 1820 N, 2,4 volte il peso.",
        ["tempo_forza_max"] = "0,25 s, prima del picco di velocità (0,31 s).",
        ["tempo_forza_max_ecc"] = "Discesa dopo un salto: 0,25 s su 0,64.",
        ["spazio_forza_max"] = "151 mm su 329 della salita.",
        ["spazio_forza_max_ecc"] = "Discesa dopo un salto: 282 mm su 466.",
        ["potenza_max"] = "1763 N × 1,791 m/s = 3157 W.",
        ["potenza_max_ecc"] = "Discesa dopo un salto: 1732 N × 1,56 m/s = 2702 W.",
        ["tempo_potenza_max"] = "0,27 s, tra la forza massima (0,25 s) e il picco di velocità (0,31 s).",
        ["tempo_potenza_max_ecc"] = "Discesa dopo un salto: 0,24 s su 0,64.",
        ["spazio_potenza_max"] = "179 mm su 329 della salita.",
        ["spazio_potenza_max_ecc"] = "Discesa dopo un salto: 263 mm su 466.",
        ["mpv"] = "329 mm ÷ 0,345 s = 0,95 m/s, dall'inizio della salita allo stacco.",
        ["percentuale_propulsiva"] = "0,345 ÷ 0,345 s × 100 = 100%: nei salti la salita finisce allo stacco.",
        ["potenza_media_spinta"] = "Media della potenza in 0,345 s = 1119 W.",
        ["rfd"] = "(1865 − 953) N ÷ 0,253 s = 3605 N/s.",
        ["rfd_ecc"] = "Discesa dopo un salto: (1820 − (−44)) N ÷ 0,185 s = 10075 N/s.",
        ["ampiezza"] = "329 mm, dall'inizio della salita allo stacco.",
        ["da_iniziale_ecc"] = "254 mm, dalla posizione in piedi al punto più basso.",
        ["ampiezza_ecc"] = "254 mm: è la prima ripetizione, quindi uguale a quello dalla posizione iniziale.",
        ["parziale_ecc"] = "254 − 254 = 0 mm: la discesa comincia dalla posizione iniziale.",
        ["oltre_iniziale"] = "222 mm nel punto più alto del volo.",
        ["durata"] = "0,345 s fino allo stacco; il volo non conta.",
        ["durata_ecc"] = "1,612 s.",
        ["rapporto_ecc_conc"] = "1,612 ÷ 0,345 = 4,7.",
        ["pausa"] = "0,568 s.",
        ["tempo_sotto_tensione"] = "1,612 + 0,568 + 0,345 = 2,525 s.",
        ["perdita"] = "Ripetizione 3: (0,954 − 0,871) ÷ 0,954 × 100 = 8,7%.",
        ["forza_max_kg"] = "1865 N ÷ 77 kg = 24,2 N/kg.",
        ["potenza_max_kg"] = "3157 W ÷ 77 kg = 41,0 W/kg.",
    };
}
