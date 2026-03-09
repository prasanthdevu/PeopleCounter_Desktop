using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Maui.ApplicationModel;
using PeopleCounterDesktop.Models;
using PeopleCounterDesktop.Services;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;

namespace PeopleCounterDesktop.ViewModels
{
    public class BuildingSensorsViewModel : INotifyPropertyChanged
    {
        private readonly PeopleCounterApiService _api;
        private readonly PeopleCounterSignalRService _signalR;

        private bool _signalRInitialized;
        private string _building = string.Empty;

        public ObservableCollection<PeopleCounterModel> Sensors { get; } = new();
        private PeriodicTimer? _statusTimer;
        private CancellationTokenSource? _pollingCts;

        public string Building
        {
            get => _building;
            private set => SetProperty(ref _building, value);
        }

        private bool _isAdmin;
        public bool IsAdmin
        {
            get => _isAdmin;
            set
            {
                if (_isAdmin != value)
                {
                    _isAdmin = value;
                    OnPropertyChanged();
                }
            }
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
            if (_signalRInitialized)
                return;

            _signalRInitialized = true;
            IsLoading = true;

            try
            {
                await LoadUserRoleAsync();
                await LoadSensorsAsync();
                await LoadSensorStatusesAsync();
                await SetupSignalRAsync();
                StartStatusPolling();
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


                foreach (var status in statuses)
                {
                    var sensor = Sensors.FirstOrDefault(s => s.Device == status.Device);
                    if (sensor != null)
                    {
                        sensor.Status = status.Status;
                        sensor.IsOnline = status.IsOnline;
                        sensor.LastSeen = status.LastSeen;
                        sensor.IpAddress = status.IpAddress;
                    }
                }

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

        private async Task LoadSensorsAsync()
        {
            Sensors.Clear();

            var data = await _api.GetSensors(Building);

            foreach (var sensor in data)
            {
                sensor.ResetCommand = new Command(() =>
                    ResetDevice(sensor).FireAndForget());

                // IsOnline & LastSeen come from backend
                Sensors.Add(sensor);
            }
        }

        // FIND THE ENTIRE METHOD AND REPLACE:
        private async Task SetupSignalRAsync()
        {
            await _signalR.StartAsync();
            await _signalR.JoinBuilding(Building);

            _signalR.Connection.On<PeopleCounterModel>(
                "SensorUpdated",
                sensor =>
                {
                    if (sensor.Location != Building) return;

                    // Search off main thread
                    var existing = Sensors
                        .FirstOrDefault(x => x.Device == sensor.Device);

                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        if (existing == null)
                        {
                            // Assign reset command before adding
                            sensor.ResetCommand = new Command(() =>
                                ResetDevice(sensor).FireAndForget());
                            sensor.Status = "Online";
                            sensor.IsOnline = true;
                            sensor.LastSeen = DateTime.Now;
                            Sensors.Add(sensor);
                        }
                        else
                        {
                            existing.Total_IN = sensor.Total_IN;
                            existing.Total_Out = sensor.Total_Out;
                            existing.Capacity = sensor.Capacity;
                            existing.TimeStamp = sensor.TimeStamp;
                            existing.Status = "Online";
                            existing.IsOnline = true;
                            sensor.LastSeen = DateTime.Now;
                            // Do NOT update Status/IsOnline here
                            // Status comes from health check only
                        }
                    });
                });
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