using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using PeopleCounterDesktop.Models;
using PeopleCounterDesktop.Services;
using PeopleCounterDesktop.Views;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Input;
using static PeopleCounterDesktop.ViewModels.BuildingSensorsViewModel;

namespace PeopleCounterDesktop.ViewModels;

public class BuildingsViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly PeopleCounterApiService _api;
    private readonly PeopleCounterSignalRService _signalR;
    private bool _initialized;
    private bool _disposed;
    private IDisposable? _buildingSummarySubscription;

    private ICommand? _resetBuildingCommand;
    public ICommand ResetBuildingCommand => _resetBuildingCommand ??=
        new Command<BuildingSummary>(async building =>
        {
            if (!IsAdmin || building == null) return;

            bool confirm = await Application.Current.MainPage.DisplayAlert(
                "Confirm Reset",
                $"Reset all devices in '{building.Building}'?",
                "Reset", "Cancel");

            if (!confirm) return;

            try
            {
                await _api.ResetBuilding(building.Building);
            }
            catch (Exception ex)
            {
                await Application.Current.MainPage.DisplayAlert(
                    "Error", ex.Message, "OK");
            }
        });

    private ICommand? _openBuildingCommand;
    public ICommand OpenBuildingCommand => _openBuildingCommand ??=
        new Command<string>(async building =>
        {
            try
            {
                await Shell.Current.GoToAsync(nameof(BuildingSensorsPage),
                    new Dictionary<string, object> { ["Building"] = building });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Navigation failed: {ex.Message}");
            }
        });

    public ObservableCollection<BuildingSummary> Buildings { get; } = new();

    private bool _isAdmin;
    public bool IsAdmin
    {
        get => _isAdmin;
        set => SetProperty(ref _isAdmin, value);
    }

    private bool _isLoading;
    public bool IsLoading
    {
        get => _isLoading;
        set => SetProperty(ref _isLoading, value);
    }

    public BuildingsViewModel(
        PeopleCounterApiService api,
        PeopleCounterSignalRService signalR)
    {
        _api = api;
        _signalR = signalR;
        IsAdmin = false;
    }

    private async Task LoadUserRoleAsync()
    {
        try
        {
            var cookie = await AuthCookieStore.GetCookie();
            if (string.IsNullOrEmpty(cookie))
            {
                IsAdmin = false;
                return;
            }

            var me = await ApiClient.Client
                .GetFromJsonAsync<UserInfo>("auth/me");

            IsAdmin = me?.Roles.Contains("Admin") == true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"LoadUserRole failed: {ex.Message}");
            IsAdmin = false;
        }
    }

    public async Task InitializeAsync()
    {
        if (_initialized)
            return;

        IsLoading = true;
        bool success = false;

        try
        {
            var buildingsTask = _api.GetBuildings();
            var roleTask = LoadUserRoleAsync();

            await Task.WhenAll(buildingsTask, roleTask);

            var data = await buildingsTask;

            Buildings.Clear();
            foreach (var b in data)
                Buildings.Add(b);

            await _signalR.StartAsync();
            await _signalR.JoinDashboard();

            _buildingSummarySubscription = _signalR.Connection.On<List<BuildingSummary>>(
                "BuildingSummaryUpdated",
                updates =>
                {
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        foreach (var u in updates)
                        {
                            var existing = Buildings
                                .FirstOrDefault(x => x.Building == u.Building);

                            if (existing == null)
                                Buildings.Add(u);
                            else
                            {
                                if (existing.TotalIn != u.TotalIn)
                                    existing.TotalIn = u.TotalIn;
                                if (existing.TotalOut != u.TotalOut)
                                    existing.TotalOut = u.TotalOut;
                                if (existing.TotalCapacity != u.TotalCapacity)
                                    existing.TotalCapacity = u.TotalCapacity;
                            }
                        }
                    });
                });

            _signalR.Reconnected += OnSignalRReconnected;

            success = true;
        }
        catch (TaskCanceledException)
        {
            Console.WriteLine("Buildings init timed out or was cancelled.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Buildings init failed: {ex.Message}");
        }
        finally
        {
            IsLoading = false;
            if (success)
                _initialized = true;
        }
    }

    private async Task OnSignalRReconnected(string? connectionId)
    {
        try
        {
            await _signalR.JoinDashboard();
            Console.WriteLine("Re-joined dashboard after reconnect.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Re-join dashboard after reconnect failed: {ex.Message}");
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _signalR.Reconnected -= OnSignalRReconnected;
        _buildingSummarySubscription?.Dispose();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected bool SetProperty<T>(
        ref T backingStore,
        T value,
        [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(backingStore, value))
            return false;

        backingStore = value;
        PropertyChanged?.Invoke(
            this,
            new PropertyChangedEventArgs(propertyName));

        return true;
    }
}
