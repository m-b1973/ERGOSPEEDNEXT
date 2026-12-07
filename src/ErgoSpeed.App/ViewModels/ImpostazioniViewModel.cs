using CommunityToolkit.Mvvm.ComponentModel;

namespace ErgoSpeed.App.ViewModels;

public sealed partial class ImpostazioniViewModel(Servizi servizi) : ObservableObject
{
    public Servizi Servizi { get; } = servizi;
}
