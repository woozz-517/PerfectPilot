using Godot;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using PerfectPilot.Core;

namespace PerfectPilot.Networking;

/// <summary>Frame-driven, nonblocking TCP client; socket ownership remains on the Godot main thread.</summary>
public partial class PiControllerClient : Node
{
    public string Host { get; set; } = "127.0.0.1";
    public int Port { get; set; } = FlightConfig.PiPort;
    public bool Enabled { get; private set; }
    public ControllerProtocol Protocol { get; } = new();
    private Socket? _socket;
    private Task? _connecting;
    private double _retryAt, _startedAt;
    private byte[] _transmit = [];
    private int _sent, _stateSequence;
    private GameStatePacket? _latest;
    private static double Now => Time.GetTicksMsec() / 1000.0;
    public bool IsLive => Enabled && _socket?.Connected == true && _connecting == null && Now - Protocol.LastInputAt <= FlightConfig.InputTimeout;
    public override void _Ready() => ProcessMode = ProcessModeEnum.Always;
    public void SetEnabled(bool value) { Enabled = value; Disconnect(); _retryAt = 0; }
    private void Disconnect()
    {
        _socket?.Dispose(); _socket = null;
        // Observe a faulted abandoned connect task so it cannot escape shutdown.
        if (_connecting is { } pending) _ = pending.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
        _connecting = null; Protocol.Reset(); _transmit = []; _sent = 0; _latest = null;
        _retryAt = Now + FlightConfig.ReconnectSeconds;
    }
    public override void _ExitTree() => Disconnect();
    public override void _Process(double delta)
    {
        if (!Enabled) return;
        try
        {
            if (_socket == null)
            {
                if (Now < _retryAt) return;
                _socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                _startedAt = Now; _connecting = _socket.ConnectAsync(Host, Port);
                return;
            }
            if (_connecting != null)
            {
                if (Now - _startedAt > 3) { Disconnect(); return; }
                if (!_connecting.IsCompleted) return;
                _connecting.GetAwaiter().GetResult(); _connecting = null; _socket.Blocking = false;
            }
            if (_socket.Poll(0, SelectMode.SelectRead) && _socket.Available == 0) { Disconnect(); return; }
            var count = Math.Min(_socket.Available, 4096);
            if (count > 0)
            {
                var data = new byte[count]; var read = _socket.Receive(data);
                if (read == 0 || !Protocol.Feed(data.AsSpan(0, read), Now)) { Disconnect(); return; }
            }
            if ((double.IsFinite(Protocol.LastInputAt) && Now - Protocol.LastInputAt > FlightConfig.InputTimeout)
                || (!double.IsFinite(Protocol.LastInputAt) && Now - _startedAt > 3)) { Disconnect(); return; }
            if (_sent == _transmit.Length && _latest is { } packet)
            {
                _transmit = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(packet with { seq = ++_stateSequence }) + "\n");
                _sent = 0; _latest = null;
            }
            if (_sent < _transmit.Length && _socket.Poll(0, SelectMode.SelectWrite))
                _sent += _socket.Send(_transmit, _sent, _transmit.Length - _sent, SocketFlags.None);
        }
        catch (SocketException e) when (e.SocketErrorCode == SocketError.WouldBlock) { }
        catch (SocketException) { Disconnect(); }
        catch (ObjectDisposedException) { Disconnect(); }
    }
    public void QueueState(string state, bool warning, bool locked, float progress, int playerHits, int enemyHits, int hp = 100, bool missileReady = false)
    {
        if (Enabled && _socket?.Connected == true)
            _latest = new("state", 0, state, warning, locked, Math.Clamp(progress, 0, 1), playerHits, enemyHits, Math.Clamp(hp, 0, 100), missileReady);
    }
}
