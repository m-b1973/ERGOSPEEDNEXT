using CommunityToolkit.Mvvm.ComponentModel;

namespace ErgoSpeed.App.ViewModels;

public sealed partial class StoricoViewModel(Servizi servizi) : ObservableObject
{
    public Servizi Servizi { get; } = servizi;
}
