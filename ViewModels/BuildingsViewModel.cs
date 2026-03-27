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
    private bool _subscribed;
    private IDisposable? _buildingSummarySubscription;

    private readonly Dictionary<string, BuildingSummary> _buildingIndex = new();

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
    }

    private async Task LoadUserRoleAsync()
    {
        // Use cached value — role does not change during a session
        if (UserSession.IsAdmin.HasValue)
        {
            IsAdmin = UserSession.IsAdmin.Value;
            return;
        }

        try
        {
            var cookie = await AuthCookieStore.GetCookie();
            if (string.IsNullOrEmpty(cookie))
            {
                IsAdmin = false;
                UserSession.IsAdmin = false;
                return;
            }

            var me = await ApiClient.Client
                .GetFromJsonAsync<UserInfo>("auth/me");

            IsAdmin = me?.Roles.Contains("Admin") == true;
            UserSession.IsAdmin = IsAdmin;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"LoadUserRole failed: {ex.Message}");
            IsAdmin = false;
        }
    }

    public async Task InitializeAsync()
    {
        IsLoading = true;
        try
        {
            var buildingsTask = _api.GetBuildings();
            var roleTask = LoadUserRoleAsync();

            await Task.WhenAll(buildingsTask, roleTask);

            var data = await buildingsTask;

            // Update in place using index — O(n) total instead of O(n²)
            var newNames = new HashSet<string>(data.Select(d => d.Building));

            // Remove stale buildings (iterate backwards to avoid index shifting)
            for (int i = Buildings.Count - 1; i >= 0; i--)
            {
                var b = Buildings[i];
                if (!newNames.Contains(b.Building))
                {
                    _buildingIndex.Remove(b.Building);
                    Buildings.RemoveAt(i);
                }
            }

            // Update existing or add new
            foreach (var d in data)
            {
                if (_buildingIndex.TryGetValue(d.Building, out var existing))
                {
                    existing.TotalIn = d.TotalIn;
                    existing.TotalOut = d.TotalOut;
                    existing.TotalCapacity = d.TotalCapacity;
                }
                else
                {
                    _buildingIndex[d.Building] = d;
                    Buildings.Add(d);
                }
            }
        }
        catch (TaskCanceledException)
        {
            Console.WriteLine("Buildings data load timed out or was cancelled.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Buildings data load failed: {ex.Message}");
        }
        finally
        {
            IsLoading = false;
        }

        // Unsubscribe first to avoid duplicate handlers, then re-subscribe
        if (_subscribed)
        {
            _signalR.Reconnected -= OnSignalRReconnected;
            _buildingSummarySubscription?.Dispose();
            _buildingSummarySubscription = null;
            _subscribed = false;
        }

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await _signalR.StartAsync(cts.Token);
            await _signalR.JoinDashboard(cts.Token);

            _buildingSummarySubscription = _signalR.Connection.On<List<BuildingSummary>>(
                "BuildingSummaryUpdated",
                updates =>
                {
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        foreach (var u in updates)
                        {
                            if (_buildingIndex.TryGetValue(u.Building, out var existing))
                            {
                                if (existing.TotalIn != u.TotalIn)
                                    existing.TotalIn = u.TotalIn;
                                if (existing.TotalOut != u.TotalOut)
                                    existing.TotalOut = u.TotalOut;
                                if (existing.TotalCapacity != u.TotalCapacity)
                                    existing.TotalCapacity = u.TotalCapacity;
                            }
                            else
                            {
                                _buildingIndex[u.Building] = u;
                                Buildings.Add(u);
                            }
                        }
                    });
                });

            _signalR.Reconnected += OnSignalRReconnected;
            _subscribed = true;
        }
        catch (TaskCanceledException)
        {
            Console.WriteLine("Buildings SignalR setup timed out or was cancelled.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Buildings SignalR setup failed: {ex.Message}");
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
        if (!_subscribed) return;

        _signalR.Reconnected -= OnSignalRReconnected;
        _buildingSummarySubscription?.Dispose();
        _buildingSummarySubscription = null;
        _subscribed = false;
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
