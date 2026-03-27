using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using System.Windows.Input;

public class PeopleCounterModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    void Notify([CallerMemberName] string? p = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));

    int _in, _out, _cap;
    DateTime _time;
    private bool _isOnline;        // ← only once
    private string _status = "Offline";
    private DateTime? _lastSeen;
    private string _ipAddress = "";

    [JsonPropertyName("deviceId")]
    public string Device { get; set; } = "";

    [JsonPropertyName("location")]
    public string Location { get; set; } = "";

    [JsonPropertyName("sublocation")]
    public string SubLocation { get; set; } = "";

    [JsonPropertyName("inCount")]
    public int Total_IN { get => _in; set { _in = value; Notify(); } }

    [JsonPropertyName("outCount")]
    public int Total_Out { get => _out; set { _out = value; Notify(); } }

    [JsonPropertyName("capacity")]
    public int Capacity { get => _cap; set { _cap = value; Notify(); } }

    [JsonPropertyName("eventTime")]
    public DateTime TimeStamp { get => _time; set { _time = value; Notify(); } }

    public ICommand ResetCommand { get; set; }

    private bool _isAdmin;
    public bool IsAdmin
    {
        get => _isAdmin;
        set { _isAdmin = value; Notify(); }
    }

    public DateTime? LastSeen
    {
        get => _lastSeen;
        set { _lastSeen = value; Notify(); }
    }

    public string IpAddress
    {
        get => _ipAddress;
        set { _ipAddress = value; Notify(); }
    }

    [JsonPropertyName("status")]
    public string Status
    {
        get => _status;
        set
        {
            _status = value;
            Notify();
            Notify(nameof(StatusColor));
            Notify(nameof(StatusText));
        }
    }

    public bool IsOnline
    {
        get => _isOnline;
        set { _isOnline = value; Notify(); }
    }

    public Color StatusColor => Status switch
    {
        "Online" => Color.FromArgb("#10B981"),  // green
        "Idle" => Color.FromArgb("#F59E0B"),  // amber
        _ => Color.FromArgb("#EF4444")   // red
    };

    public string StatusText => Status switch
    {
        "Online" => "Online",
        "Idle" => "Idle",
        _ => "Offline"
    };
}

public class SensorStatusDto
{
    [JsonPropertyName("device")]
    public string Device { get; set; } = "";

    [JsonPropertyName("location")]
    public string Location { get; set; } = "";

    [JsonPropertyName("isOnline")]
    public bool IsOnline { get; set; }

    [JsonPropertyName("lastSeen")]
    public DateTime? LastSeen { get; set; }

    [JsonPropertyName("ipAddress")]
    public string IpAddress { get; set; } = "";

    [JsonPropertyName("status")]
    public string Status { get; set; } = "Offline";  // ← ADD
}