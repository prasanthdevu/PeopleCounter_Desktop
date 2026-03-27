using PeopleCounterDesktop.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;


namespace PeopleCounterDesktop.Services
{
    public class PeopleCounterApiService
    {
        private readonly HttpClient _httpClient = ApiClient.Client;

        public async Task<List<BuildingSummary>> GetBuildings(CancellationToken ct = default)
        {
            return await _httpClient
                .GetFromJsonAsync<List<BuildingSummary>>("mqtt/buildings", ct)
                ?? new List<BuildingSummary>();
        }

        public async Task<List<PeopleCounterModel>> GetSensors(string building, CancellationToken ct = default)
        {
            return await _httpClient.GetFromJsonAsync<List<PeopleCounterModel>>($"mqtt/building/{building}", ct)
                ?? new List<PeopleCounterModel>();
        }

        public async Task<bool> Login(LoginRequest request, CancellationToken ct = default)
        {
            var response = await _httpClient.PostAsJsonAsync("auth/login", request, ct);
            if (!response.IsSuccessStatusCode)
                return false;

            if (response.Headers.TryGetValues("Set-Cookie", out var cookies))
            {
                var raw = cookies.First();
                var cookie = raw.Split(';')[0];
                await AuthCookieStore.SaveCookie(cookie);
            }

            return true;
        }

        public async Task<bool> IsLoggedInAsync(CancellationToken ct = default)
        {
            var response = await _httpClient.GetAsync("auth/me", ct);
            return response.IsSuccessStatusCode;
        }

        public async Task Logout(CancellationToken ct = default)
        {
            await _httpClient.PostAsync("auth/logout", null, ct);
        }

        public async Task ResetDevice(string device, CancellationToken ct = default)
        {
            var response = await _httpClient.PostAsync($"device/{device}/reset", null, ct);

            if (response.StatusCode == HttpStatusCode.Forbidden)
                throw new Exception("You are not authorized (Admin only)");

            if (response.StatusCode == HttpStatusCode.Unauthorized)
                throw new Exception("Not logged in");

            response.EnsureSuccessStatusCode();
        }

        public async Task ResetBuilding(string building, CancellationToken ct = default)
        {
            var response = await _httpClient
                .PostAsync($"device/building/{Uri.EscapeDataString(building)}/reset", null, ct);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
                throw new UnauthorizedAccessException("Not logged in");

            if (response.StatusCode == HttpStatusCode.Forbidden)
                throw new UnauthorizedAccessException("Admin access required");

            response.EnsureSuccessStatusCode();
        }

        public async Task<List<SensorTrendDto>> GetTrendAsync(string deviceId, DateTime from, DateTime to, string bucket, CancellationToken ct = default)
        {
            var fromStr = from.ToString("o");
            var toStr = to.ToString("o");

            var url =
                $"device/trend?" +
                $"deviceId={Uri.EscapeDataString(deviceId)}" +
                $"&from={Uri.EscapeDataString(fromStr)}" +
                $"&to={Uri.EscapeDataString(toStr)}" +
                $"&bucket={bucket}";

            return await _httpClient.GetFromJsonAsync<List<SensorTrendDto>>(url, ct)
                   ?? new();
        }

        public async Task<List<SensorTrendDto>> GetTrendLocationAsync(string location, DateTime from, DateTime to, string bucket, CancellationToken ct = default)
        {
            var fromStr = from.ToString("o");
            var toStr = to.ToString("o");

            var url =
                $"device/trendlocation?" +
                $"location={Uri.EscapeDataString(location)}" +
                $"&from={Uri.EscapeDataString(fromStr)}" +
                $"&to={Uri.EscapeDataString(toStr)}" +
                $"&bucket={bucket}";

            return await _httpClient.GetFromJsonAsync<List<SensorTrendDto>>(url, ct)
                   ?? new();
        }

        public async Task<List<string>> GetDevicesAsync(CancellationToken ct = default)
        {
            return await _httpClient.GetFromJsonAsync<List<string>>("device/list", ct)
                   ?? new();
        }

        public async Task<List<string>> GetLocationAsync(CancellationToken ct = default)
        {
            return await _httpClient.GetFromJsonAsync<List<string>>("device/location", ct)
                   ?? new();
        }

        public async Task<List<SensorStatusDto>> GetSensorStatuses(CancellationToken ct = default)
        {
            var response = await ApiClient.Client.GetFromJsonAsync<List<SensorStatusDto>>("device/status", ct);
            return response ?? new List<SensorStatusDto>();
        }

        public async Task<List<Models.DailyComparisonDto>> GetDailyComparisonAsync(
            DateTime date,
            string building = null,
            string sensor = null,
            CancellationToken ct = default)
        {
            var dateStr = date.ToString("yyyy-MM-dd");
            string url;

            if (!string.IsNullOrWhiteSpace(building))
                url = $"device/daily-comparison?date={Uri.EscapeDataString(dateStr)}&building={Uri.EscapeDataString(building)}";
            else
                url = $"device/daily-comparison?date={Uri.EscapeDataString(dateStr)}&deviceId={Uri.EscapeDataString(sensor ?? "")}";

            var response = await _httpClient.GetAsync(url, ct);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return new();

            response.EnsureSuccessStatusCode();

            return await response.Content.ReadFromJsonAsync<List<Models.DailyComparisonDto>>(cancellationToken: ct)
                   ?? new();
        }

    }
}
