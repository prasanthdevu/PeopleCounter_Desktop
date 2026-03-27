using Microsoft.Maui.Controls;
using PeopleCounterDesktop.Services;
using PeopleCounterDesktop.ViewModels;

namespace PeopleCounterDesktop.Views;

[QueryProperty(nameof(Building), "Building")]
public partial class BuildingSensorsPage : ContentPage
{
    private readonly PeopleCounterSignalRService _signalR;
    private BuildingSensorsViewModel? _vm;
    private readonly IServiceProvider _services;
    public string Building { get; set; }

    public BuildingSensorsPage(
        PeopleCounterSignalRService signalR, IServiceProvider services)
    {
        InitializeComponent();
        _signalR = signalR;
        _services = services;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        _vm = _services.GetRequiredService<BuildingSensorsViewModel>();
        _vm.SetBuilding(Building);
        BindingContext = _vm;

        await _vm.InitializeAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();

        _vm?.Dispose();
        _vm = null;

        if (_signalR.IsConnected)
        {
            Task.Run(async () =>
            {
                try
                {
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                    await _signalR.LeaveBuilding(Building, cts.Token);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"SignalR Leave skipped: {ex.Message}");
                }
            });
        }
    }
}
