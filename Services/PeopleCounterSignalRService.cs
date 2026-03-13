using Microsoft.AspNetCore.SignalR.Client;
using System.Text.Json;
using System.Threading.Tasks;

namespace PeopleCounterDesktop.Services
{
    public class PeopleCounterSignalRService
    {
        public HubConnection Connection { get; }

        public bool IsConnected =>
            Connection?.State == HubConnectionState.Connected;

        public event Func<string?, Task>? Reconnected;

        public PeopleCounterSignalRService()
        {
            Connection = new HubConnectionBuilder()
               .WithUrl("http://10.10.66.50:5000/peopleCounterHub")
               .AddJsonProtocol(options =>
               {
                   options.PayloadSerializerOptions.PropertyNameCaseInsensitive = true;
                   options.PayloadSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
               })
               .WithAutomaticReconnect()
               .Build();

            Connection.Reconnected += async connectionId =>
            {
                if (Reconnected != null)
                    await Reconnected.Invoke(connectionId);
            };

            Connection.Closed += ex =>
            {
                Console.WriteLine($"SignalR connection closed: {ex?.Message ?? "no error"}");
                return Task.CompletedTask;
            };
        }

        public async Task StartAsync(CancellationToken ct = default)
        {
            if (Connection.State == HubConnectionState.Disconnected)
                await Connection.StartAsync(ct);
        }

        public async Task JoinDashboard(CancellationToken ct = default)
        {
            if (IsConnected)
                await Connection.InvokeAsync("JoinDashboard", ct);
        }

        public async Task JoinBuilding(string building, CancellationToken ct = default)
        {
            if (IsConnected)
                await Connection.InvokeAsync("JoinBuilding", building, ct);
        }

        public async Task LeaveBuilding(string building, CancellationToken ct = default)
        {
            if (IsConnected)
                await Connection.InvokeAsync("LeaveBuilding", building, ct);
        }

        public async Task StopAsync(CancellationToken ct = default)
        {
            if (Connection.State != HubConnectionState.Disconnected)
                await Connection.StopAsync(ct);
        }
    }
}
