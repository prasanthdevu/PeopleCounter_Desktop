using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Maui.ApplicationModel;
using PeopleCounterDesktop.Models;
using PeopleCounterDesktop.Services;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;

namespace PeopleCounterDesktop.ViewModels
{
    public class BuildingSensorsViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly PeopleCounterApiService _api;
        private readonly PeopleCounterSignalRService _signalR;

        private string _building = string.Empty;

        public ObservableCollection<PeopleCounterModel> Sensors { get; } = new();

        // O(1) lookup for SignalR updates and status polling — kept in sync with Sensors
        // All access happens on the main thread so a plain Dictionary is sufficient
        private readonly Dictionary<string, PeopleCounterModel> _sensorIndex = new();

        private PeriodicTimer? _statusTimer;
        private CancellationTokenSource? _pollingCts;
        private IDisposable? _sensorUpdatedSubscription;
        private bool _disposed;

        public string Building
        {
            get => _building;
            private set => SetProperty(ref _building, value);
        }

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

        public BuildingSensorsViewModel(
            PeopleCounterApiService api,
            PeopleCounterSignalRService signalR)
        {
            _api = api;
            _signalR = signalR;
        }

        public void SetBuilding(string building)
        {
            Building = building;
        }

        public async Task InitializeAsync()
        {
            IsLoading = true;

            try
            {
                await Task.WhenAll(
                    LoadUserRoleAsync(),
                    LoadSensorsAsync()
                );

                await LoadSensorStatusesAsync();

                await SetupSignalRAsync();
                StartStatusPolling();
            }
            catch (TaskCanceledException)
            {
                Console.WriteLine("BuildingSensors init timed out or was cancelled.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"BuildingSensors init failed: {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        private async Task LoadSensorStatusesAsync()
        {
            try
            {
                var statuses = await _api.GetSensorStatuses();

                // All collection and index access must happen on the main thread
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    foreach (var status in statuses)
                    {
                        if (_sensorIndex.TryGetValue(status.Device, out var sensor))
                        {
                            sensor.Status = status.Status;
                            sensor.IsOnline = status.IsOnline;
                            sensor.LastSeen = status.LastSeen;
                            sensor.IpAddress = status.IpAddress;
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Status fetch failed: {ex.Message}");
            }
        }

        private void StartStatusPolling()
        {
            _pollingCts = new CancellationTokenSource();
            _statusTimer = new PeriodicTimer(TimeSpan.FromMinutes(2));

            Task.Run(async () =>
            {
                try
                {
                    while (await _statusTimer.WaitForNextTickAsync(_pollingCts.Token))
                    {
                        try
                        {
                            await LoadSensorStatusesAsync();
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"Status poll error: {ex.Message}");
                        }
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    Console.WriteLine($"Polling loop died: {ex.Message}");
                }
            });
        }

        public void StopPolling()
        {
            _pollingCts?.Cancel();
            _statusTimer?.Dispose();
            _pollingCts?.Dispose();
            _statusTimer = null;
            _pollingCts = null;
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

        private async Task LoadSensorsAsync()
        {
            try
            {
                var data = await _api.GetSensors(Building);

                MainThread.BeginInvokeOnMainThread(() =>
                {
                    _sensorIndex.Clear();
                    Sensors.Clear();
                    foreach (var sensor in data)
                    {
                        sensor.IsAdmin = IsAdmin;
                        sensor.ResetCommand = new Command(() =>
                            ResetDevice(sensor).FireAndForget());
                        _sensorIndex[sensor.Device] = sensor;
                        Sensors.Add(sensor);
                    }
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"LoadSensors failed: {ex.Message}");
            }
        }

        private async Task SetupSignalRAsync()
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await _signalR.StartAsync(cts.Token);
            await _signalR.JoinBuilding(Building, cts.Token);

            _sensorUpdatedSubscription = _signalR.Connection.On<PeopleCounterModel>(
                "SensorUpdated",
                sensor =>
                {
                    if (sensor.Location != Building) return;

                    // All index and collection access on main thread — thread-safe
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        if (_sensorIndex.TryGetValue(sensor.Device, out var existing))
                        {
                            existing.Total_IN = sensor.Total_IN;
                            existing.Total_Out = sensor.Total_Out;
                            existing.Capacity = sensor.Capacity;
                            existing.TimeStamp = sensor.TimeStamp;
                            existing.Status = "Online";
                            existing.IsOnline = true;
                            existing.LastSeen = DateTime.Now;
                        }
                        else
                        {
                            sensor.IsAdmin = IsAdmin;
                            sensor.ResetCommand = new Command(() =>
                                ResetDevice(sensor).FireAndForget());
                            sensor.Status = "Online";
                            sensor.IsOnline = true;
                            sensor.LastSeen = DateTime.Now;
                            _sensorIndex[sensor.Device] = sensor;
                            Sensors.Add(sensor);
                        }
                    });
                });

            _signalR.Reconnected += OnSignalRReconnected;
        }

        private async Task OnSignalRReconnected(string? connectionId)
        {
            try
            {
                await _signalR.JoinBuilding(Building);
                Console.WriteLine($"Re-joined building '{Building}' after reconnect.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Re-join building after reconnect failed: {ex.Message}");
            }
        }

        public async Task ResetDevice(PeopleCounterModel device)
        {
            if (device == null) return;

            await _api.ResetDevice(device.Device);

            MainThread.BeginInvokeOnMainThread(() =>
            {
                device.Total_IN = 0;
                device.Total_Out = 0;
                device.Capacity = 0;
                device.TimeStamp = DateTime.Now;
            });
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _signalR.Reconnected -= OnSignalRReconnected;
            _sensorUpdatedSubscription?.Dispose();
            StopPolling();
        }

        public record UserInfo(string Username, List<string> Roles);

        public event PropertyChangedEventHandler? PropertyChanged;

        protected bool SetProperty<T>(
            ref T backingStore,
            T value,
            [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(backingStore, value))
                return false;

            backingStore = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        protected void OnPropertyChanged(
            [CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(propertyName));
        }
    }
}

public static class TaskExtensions
{
    public static void FireAndForget(this Task task)
    {
        task.ContinueWith(t =>
        {
            if (t.IsFaulted)
                Console.WriteLine(
                    $"FireAndForget error: {t.Exception?.GetBaseException().Message}");
        }, TaskContinuationOptions.OnlyOnFaulted);
    }
}
