using Godot;
using PerfectPilot.Core;
namespace PerfectPilot.Missions;

public enum FlightMode { Training, Combat }
public enum MissionKind { Dogfight, Survival, Defend, Escort, Strike, Ace, Finale }
public sealed class StageDefinition
{
    public int Number { get; init; }
    public string Name { get; set; } = "";
    public List<Vector3> Points { get; set; } = [];
    public float Radius { get; set; }
    public float Seconds { get; set; }
    public bool Obstacles { get; set; }
    public bool Corridor { get; set; }
    public bool Posts { get; set; }
    public string Theme { get; set; } = "COAST";
    public MissionKind Kind { get; set; }
    public int Targets { get; set; }
    public int Simultaneous { get; set; }
    public int Damage { get; set; }
    public float Interval { get; set; }
    public float Speed { get; set; }
    public float Grace { get; set; }
}

/// <summary>One source of truth for menu previews and the twenty playable stages.</summary>
public static class StageCatalog
{
    public static readonly string[] Labels = ["견습 파일럿", "초보 파일럿", "훈련 파일럿", "숙련 파일럿", "정예 파일럿", "베테랑 파일럿", "전문 파일럿", "마스터 파일럿", "에이스 파일럿", "퍼펙트 파일럿"];
    private static readonly string[] TrainingNames = ["첫 비행", "고도 조절", "넓은 선회", "슬라럼 입문", "상승과 하강", "장애물 게이트", "좁은 통로", "장애물 슬라럼", "정밀 비행", "종합 비행 시험"];
    private static readonly int[] Counts = [5, 6, 6, 7, 8, 8, 9, 10, 12, 16];
    private static readonly float[] Radii = [65, 60, 55, 50, 50, 48, 45, 40, 38, 35];
    private static readonly MissionKind[] Kinds = [MissionKind.Dogfight, MissionKind.Survival, MissionKind.Defend, MissionKind.Defend, MissionKind.Escort, MissionKind.Escort, MissionKind.Strike, MissionKind.Strike, MissionKind.Ace, MissionKind.Finale];
    private static readonly string[] CombatNames = ["첫 출격", "미사일 회피 생존", "기지 방어", "기지 방어 강화", "수송기 호위", "위험 지역 호위", "대공포 제압", "도심 목표 공격", "에이스 편대", "최종 작전과 귀환"];
    public static string Label(int number) => Labels[Math.Clamp(number, 1, 10) - 1];
    public static StageDefinition Create(FlightMode mode, int number)
    {
        if (number < 1 || number > 10) throw new ArgumentOutOfRangeException(nameof(number));
        if (mode == FlightMode.Combat) return Combat(number);
        var n = number; var data = new StageDefinition { Number = n, Name = TrainingNames[n - 1], Radius = Radii[n - 1] * .5f, Obstacles = n >= 6, Corridor = n is 7 or 10, Posts = n is 8 or 10, Theme = n <= 4 ? "COAST" : n <= 6 ? "CANYON" : "CITY" };
        var previous = new Vector3(0, FlightConfig.StartAltitude, 0); var length = 0f;
        for (var i = 0; i < Counts[n - 1]; i++)
        {
            var x = n >= 3 ? Mathf.Sin(i * 1.1f) * (80 + 12 * n) : 0;
            var altitude = FlightConfig.StartAltitude + (n == 2 || n >= 5 ? Mathf.Sin(i * .8f) * (70 + 10 * n) : 0);
            var point = new Vector3(x, altitude, -(i + 1) * (450 + 15 * n));
            data.Points.Add(point); length += previous.DistanceTo(point); previous = point;
        }
        data.Seconds = Mathf.Ceil((length / FlightConfig.CruiseSpeed * 2 + 45) / 15) * 15;
        if (n == 1)
        {
            data.Name = "이륙과 랜딩기어"; data.Points = [new(0, 150, -700), new(0, 300, -1500), new(0, 500, -2400)];
            data.Radius = 65; data.Seconds = 180; data.Obstacles = false;
        }
        else if (n == 2)
        {
            data.Name = "착륙과 정지"; data.Points = [new(0, 160, 1150), new(0, 80, 650), new(0, 40, 250)];
            data.Radius = 60; data.Seconds = 180; data.Obstacles = false;
        }
        else
        {
            data.Points = [new(0, 140, -450), new(0, 350, -1200), .. data.Points.Select(p => p + new Vector3(0, 0, -1500))];
            data.Seconds += 100;
        }
        return data;
    }
    private static StageDefinition Combat(int n) => new()
    {
        Number = n,
        Name = CombatNames[n - 1],
        Kind = Kinds[n - 1],
        Targets = n == 2 ? 1000 : n * 2 + 2,
        Simultaneous = Math.Min(5, 2 + n / 3),
        Damage = 5 + n,
        Interval = Math.Max(1.5f, 3 - n * .15f),
        Grace = 2,
        Seconds = n == 2 ? 120 : 150 + n * 30,
        Speed = 48 + n - 1
    };
    public static string Key(FlightMode mode) => mode == FlightMode.Training ? "TRAINING" : "COMBAT";
}
