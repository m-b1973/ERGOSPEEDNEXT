using System.Windows;
using System.Windows.Media;
using ErgoSpeed.Analysis.Profili;

namespace ErgoSpeed.App;

/// <summary>Pennelli del tema (Tema.xaml) per i ViewModel.</summary>
public static class Colori
{
    public static Brush Pannello => Risorsa("Pannello");
    public static Brush Testo => Risorsa("Testo");
    public static Brush TestoSecondario => Risorsa("TestoSecondario");
    public static Brush Accento => Risorsa("Accento");
    public static Brush Verde => Risorsa("Verde");
    public static Brush Giallo => Risorsa("Giallo");
    public static Brush TestoSuColore => Risorsa("TestoSuColore");
    public static Brush Rosso => Risorsa("Rosso");

    /// <summary>Colore della perdita di velocità (§10); senza valutazione: verde.</summary>
    public static Brush Zona(ColoreZona? colore) => colore switch
    {
        ColoreZona.Rosso => Rosso,
        ColoreZona.Giallo => Giallo,
        _ => Verde,
    };

    private static Brush Risorsa(string chiave) => (Brush)Application.Current.Resources[chiave];
}
