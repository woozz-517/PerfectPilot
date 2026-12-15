using Godot;
using System.Text.Json;
namespace PerfectPilot.Missions;

/// <summary>Version-compatible progress; writes through a temporary file and replaces atomically.</summary>
public sealed class PilotProgress
{
    public Dictionary<string, int> Completed { get; private set; } = new() { { "TRAINING", 0 }, { "COMBAT", 0 } };
    public Dictionary<string, string> Medals { get; private set; } = [];
    public bool AllStagesUnlocked { get; set; } = true;
    public string SaveError { get; private set; } = "";
    private readonly string _path;
    private readonly bool _memoryOnly;
    public PilotProgress(bool memoryOnly = false, string path = "user://pilot_progress.json")
    {
        _memoryOnly = memoryOnly; _path = ProjectSettings.GlobalizePath(path);
        if (memoryOnly || !System.IO.File.Exists(_path)) return;
        try
        {
            using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(_path)); var r = doc.RootElement;
            foreach (var key in Completed.Keys.ToArray())
                if (r.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var n) && double.IsFinite(n)) Completed[key] = (int)Math.Clamp(n, 0, 10);
            if (r.TryGetProperty("medals", out var medals) && medals.ValueKind == JsonValueKind.Object)
                foreach (var value in medals.EnumerateObject()) if (value.Value.ValueKind == JsonValueKind.String) Medals[value.Name] = value.Value.GetString()!;
        }
        catch (Exception e) when (e is IOException or JsonException or InvalidOperationException) { SaveError = "진행 기록을 읽지 못했습니다"; }
    }
    public bool Unlocked(FlightMode mode, int number) => number is >= 1 and <= 10 && (AllStagesUnlocked || number <= Completed[StageCatalog.Key(mode)] + 1);
    public int HighestUnlocked(FlightMode mode) => AllStagesUnlocked ? 10 : Math.Min(10, Completed[StageCatalog.Key(mode)] + 1);
    private static int Rank(string medal) => medal switch { "GOLD" => 3, "SILVER" => 2, "BRONZE" or "CLEAR" => 1, _ => 0 };
    public bool Record(FlightMode mode, int number, string medal)
    {
        if (!Unlocked(mode, number)) return false;
        var modeKey = StageCatalog.Key(mode); Completed[modeKey] = Math.Max(Completed[modeKey], number);
        var key = $"{modeKey}-{number}";
        if (Rank(medal) >= Rank(Medals.GetValueOrDefault(key, ""))) Medals[key] = medal;
        return Save();
    }
    public bool Reset()
    {
        var oldCompleted = Completed; var oldMedals = Medals;
        Completed = new() { { "TRAINING", 0 }, { "COMBAT", 0 } }; Medals = [];
        if (Save()) return true;
        Completed = oldCompleted; Medals = oldMedals; return false;
    }
    private bool Save()
    {
        if (_memoryOnly) return true;
        try
        {
            var data = new Dictionary<string, object> { { "TRAINING", Completed["TRAINING"] }, { "COMBAT", Completed["COMBAT"] }, { "medals", Medals } };
            System.IO.File.WriteAllText(_path + ".tmp", JsonSerializer.Serialize(data));
            System.IO.File.Move(_path + ".tmp", _path, true); SaveError = ""; return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { SaveError = "진행 기록 저장 실패"; return false; }
    }
}
