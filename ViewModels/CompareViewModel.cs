using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PeopleCounterDesktop.Models;
using PeopleCounterDesktop.Services;
using System.Collections.ObjectModel;

namespace PeopleCounterDesktop.ViewModels
{
    public partial class CompareViewModel : ObservableObject
    {
        private readonly PeopleCounterApiService _api;

        public ObservableCollection<string> DeviceList { get; } = new();
        public ObservableCollection<string> BuildingList { get; } = new();
        public ObservableCollection<DailyComparisonDto> Results { get; } = new();

        public string[] FilterTypes { get; } = { "Building", "Device" };

        [ObservableProperty] private string selectedFilterType = "Building";
        [ObservableProperty] private string selectedBuilding;
        [ObservableProperty] private string selectedDevice;
        [ObservableProperty] private DateTime selectedDate = DateTime.Today;
        [ObservableProperty] private bool isLoading;
        [ObservableProperty] private bool hasResults;

        public bool IsBuilding => SelectedFilterType == "Building";
        public bool IsDevice => SelectedFilterType == "Device";

        partial void OnSelectedFilterTypeChanged(string value)
        {
            OnPropertyChanged(nameof(IsBuilding));
            OnPropertyChanged(nameof(IsDevice));
        }

        public CompareViewModel(PeopleCounterApiService api)
        {
            _api = api ?? throw new ArgumentNullException(nameof(api));
        }

        public async Task Init()
        {
            Results.Clear();
            HasResults = false;
            DeviceList.Clear();
            BuildingList.Clear();
            SelectedDate = DateTime.Today;
            SelectedFilterType = "Building";

            var devicesTask = _api.GetDevicesAsync();
            var buildingsTask = _api.GetBuildings();
            await Task.WhenAll(devicesTask, buildingsTask);

            foreach (var d in await devicesTask)
                DeviceList.Add(d);

            foreach (var b in await buildingsTask)
                BuildingList.Add(b.Building);

            SelectedDevice = DeviceList.FirstOrDefault();
            SelectedBuilding = BuildingList.FirstOrDefault();
        }

        [RelayCommand]
        private async Task SearchAsync()
        {
            if (SelectedFilterType == "Building" && string.IsNullOrWhiteSpace(SelectedBuilding))
                return;

            if (SelectedFilterType == "Device" && string.IsNullOrWhiteSpace(SelectedDevice))
                return;

            IsLoading = true;
            Results.Clear();
            HasResults = false;

            try
            {
                List<DailyComparisonDto> result;

                if (SelectedFilterType == "Building")
                    result = await _api.GetDailyComparisonAsync(SelectedDate, building: SelectedBuilding);
                else
                    result = await _api.GetDailyComparisonAsync(SelectedDate, sensor: SelectedDevice);

                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    foreach (var item in result)
                        Results.Add(item);

                    HasResults = Results.Count > 0;
                    IsLoading = false;
                });
            }
            catch (Exception ex)
            {
                await MainThread.InvokeOnMainThreadAsync(async () =>
                {
                    IsLoading = false;
                    var page = Application.Current?.MainPage;
                    if (page is not null)
                        await page.DisplayAlert("Search Failed", ex.Message, "OK");
                });
            }
        }
    }
}
