using System.Text;
using System.Text.Json;

namespace PerfectPilot.Networking;

public readonly record struct FlightControls(float X = 0, float Y = 0, float Throttle = .5f, bool Missile = false, bool Camera = false, bool Gear = false)
{
    public FlightControls() : this(0, 0, .5f, false, false, false) { }
}

/// <summary>Validates newline-delimited Python controller packets before changing any input state.</summary>
public sealed class ControllerProtocol
{
    public const int MaxBufferedBytes = 8192;
    private readonly List<byte> _buffer = [];
    private int _sequence = -1, _missile = -1, _camera = -1, _gear = -1;
    private bool _pendingMissile, _pendingCamera, _pendingGear;
    private FlightControls _controls = new();
    public double LastInputAt { get; private set; } = double.NegativeInfinity;
    public int AcceptedPackets { get; private set; }

    public void Reset()
    {
        _buffer.Clear(); _sequence = _missile = _camera = _gear = -1;
        _pendingMissile = _pendingCamera = _pendingGear = false;
        _controls = new(); LastInputAt = double.NegativeInfinity;
    }

    public bool Feed(ReadOnlySpan<byte> bytes, double now)
    {
        if (_buffer.Count + bytes.Length > MaxBufferedBytes) return false;
        foreach (var b in bytes)
        {
            if (b == 10)
            {
                Accept(Encoding.UTF8.GetString(_buffer.ToArray()), now);
                _buffer.Clear();
            }
            else _buffer.Add(b);
        }
        return true;
    }

    public bool Accept(string json, double now)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("type", out var type) || type.GetString() != "input") return false;
            if (!Counter(root, "seq", out var seq) || seq <= _sequence || !Number(root, "x", out var x) || !Number(root, "y", out var y)
                || !Counter(root, "missile_event", out var missile) || !Counter(root, "camera_event", out var camera)) return false;
            var throttle = .5;
            if (root.TryGetProperty("throttle", out _) && !Number(root, "throttle", out throttle)) return false;
            var gear = Math.Max(0, _gear);
            if (root.TryGetProperty("gear_event", out _) && !Counter(root, "gear_event", out gear)) return false;
            if (missile < _missile || camera < _camera || gear < _gear) return false;
            // Reconnection seeds counters: a held button must not launch an old missile.
            if (_sequence >= 0)
            {
                _pendingMissile |= missile > _missile; _pendingCamera |= camera > _camera; _pendingGear |= gear > _gear;
            }
            _sequence = seq; _missile = missile; _camera = camera; _gear = gear;
            _controls = new((float)Math.Clamp(x, -1, 1), (float)Math.Clamp(y, -1, 1), (float)Math.Clamp(throttle, 0, 1));
            LastInputAt = now; AcceptedPackets++; return true;
        }
        catch (JsonException) { return false; }
        catch (InvalidOperationException) { return false; }
    }

    private static bool Number(JsonElement root, string key, out double value)
    {
        value = 0;
        return root.TryGetProperty(key, out var item) && item.ValueKind == JsonValueKind.Number && item.TryGetDouble(out value) && double.IsFinite(value);
    }
    private static bool Counter(JsonElement root, string key, out int value)
    {
        value = 0;
        if (!Number(root, key, out var n) || n < 0 || n > int.MaxValue || Math.Truncate(n) != n) return false;
        value = (int)n; return true;
    }
    public FlightControls Consume(bool live)
    {
        var result = live ? _controls with { Missile = _pendingMissile, Camera = _pendingCamera, Gear = _pendingGear } : new FlightControls();
        _pendingMissile = _pendingCamera = _pendingGear = false;
        return result;
    }
}

public readonly record struct GameStatePacket(
    string type, int seq, string game_state, bool warning, bool target_locked, float lock_progress, int player_hit_event, int enemy_hit_event, int hp, bool missile_ready);
