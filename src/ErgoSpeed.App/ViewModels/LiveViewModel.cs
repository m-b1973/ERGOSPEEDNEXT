using CommunityToolkit.Mvvm.ComponentModel;

namespace ErgoSpeed.App.ViewModels;

public sealed partial class LiveViewModel(Servizi servizi) : ObservableObject
{
    public Servizi Servizi { get; } = servizi;
    public bool SerieInCorso => false;
    public Task FermaSeInCorsoAsync() => Task.CompletedTask;
}
