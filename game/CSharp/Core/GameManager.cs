using Godot;
using PerfectPilot.Combat;
using PerfectPilot.Flight;
using PerfectPilot.Missions;
using PerfectPilot.UI;
using PerfectPilot.Visuals;
using PerfectPilot.World;
namespace PerfectPilot.Core;

/// <summary>Owns the mission lifecycle. Flight, combat, presentation and transport remain separate.</summary>
public partial class GameManager : Node3D
{
    public PlayerJet Player { get; } = new();
    public FlightCamera CameraRig { get; } = new();
    public FlightInput InputSource { get; } = new();
    public MissileCombat Combat { get; } = new();
    public MissileLock Seeker { get; } = new();
    public PilotProgress Progress { get; private set; } = null!;
    public FlightHud Hud { get; private set; } = null!;
    public List<EnemyJet> Enemies { get; } = [];
    public List<MissionTarget> GroundTargets { get; } = [];
    public TrainingCourse? Course { get; private set; }
    public MissionTarget? Objective { get; private set; }
    public FlightMode Mode { get; private set; } = FlightMode.Combat;
    public StageDefinition Definition { get; private set; } = StageCatalog.Create(FlightMode.Combat, 1);
    public int StageNumber { get; private set; } = 1;
    public string State { get; private set; } = "MENU";
    public string Phase { get; private set; } = "TAKEOFF";
    public string Notice { get; private set; } = "";
    public string Warning { get; private set; } = "";
    public string CrashReason { get; private set; } = "";
    public int Kills { get; private set; }
    public float Remaining { get; private set; }
    public bool MissionActive { get; private set; }
    public int PlayerHitEvent { get; private set; }
    public int EnemyHitEvent { get; private set; }
    private readonly RandomNumberGenerator _random = new();
    private Node3D? _region;
    private float _noticeTime, _spawnAfter = -1, _crashClock, _launchTime, _stateTimer;
    private int _spawnIndex;
    private bool _waterCrash, _returning, _takeoffReady;
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always; _random.Randomize(); Progress = new(OS.GetCmdlineUserArgs().Contains("--self-test"));
        FlightWorld.Build(this); AddChild(InputSource); AddChild(Player); AddChild(CameraRig); AddChild(Combat);
        Combat.Message += ShowNotice; Player.Damaged += amount => { if (State == "PLAYING") { PlayerHitEvent++; CameraRig.HitShake(amount); } };
        Hud = new FlightHud { Game = this }; AddChild(Hud); CameraRig.Step(0, Player); Finish("MENU");
        Callable.From(Startup).CallDeferred();
    }
    private async void Startup()
    {
        try
        {
            var args = OS.GetCmdlineUserArgs();
            if(args.Contains("--keyboard-test")){await PerfectPilot.Tests.KeyboardInputTests.Run(this);return;}
            if (args.Contains("--network-test")) { await PerfectPilot.Tests.NetworkTests.Run(this); return; }
            if (args.Contains("--self-test")) { await PerfectPilot.Tests.SelfTests.Run(this); return; }
            var preview = Array.IndexOf(args, "--preview");
            if (preview >= 0 && preview + 1 < args.Length)
            {
                var kind = args[preview + 1];
                if (kind == "stages") Hud.PreviewStages(FlightMode.Training);
                if (kind is "training" or "cockpit" or "combat" or "landing")
                {
                    StartMode(kind == "combat" ? FlightMode.Combat : FlightMode.Training, kind == "landing" ? 2 : 1);
                    if (kind != "landing") { Player.Grounded = false; Player.Position = new(0, 650, -900); Player.Speed = 55; InputSource.KeyboardThrottle = .5f; Phase = "FLIGHT"; }
                    if (kind == "cockpit") CameraRig.Toggle(Player); CameraRig.Step(0, Player);
                }
            }
            var capture = Array.IndexOf(args, "--capture");
            if (capture >= 0 && capture + 1 < args.Length)
            {
                for (var i = 0; i < 12; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                var error = GetViewport().GetTexture().GetImage().SavePng(args[capture + 1]); GetTree().Quit(error == Error.Ok ? 0 : 1);
            }
        }
        catch (Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
    }
    public void StartMode(FlightMode mode, int number)
    {
        if (!Progress.Unlocked(mode, number)) return; GetTree().Paused = false; ClearMission();
        Mode = mode; StageNumber = number; Definition = StageCatalog.Create(mode, number);
        Player.SetGroundStart(); InputSource.KeyboardThrottle = 0; Phase = "TAKEOFF";
        if (mode == FlightMode.Training && number == 2)
        {
            Player.Grounded = false; Player.Position = new(1950, 260, 600); Player.Yaw = Mathf.Pi / 2; Player.Rotation = new(0, Mathf.Pi / 2, 0);
            Player.Speed = 38; Player.GearDown = false; Player.Gear.Extension = 0; Player.Gear.Step(0, false); InputSource.KeyboardThrottle = 1f / 3; Phase = "LANDING";
        }
        if (mode == FlightMode.Training)
        {
            Course = new() { Definition = Definition, Origin = Player.Position }; AddChild(Course);
            _region = new(); AddChild(_region); Airfield.Scenery(_region, Definition.Points, Definition.Theme);
        }
        Remaining = Definition.Seconds; State = InputSource.UsePi && !InputSource.Tcp.IsLive ? "WAITING" : "PLAYING";
        GetTree().Paused = State != "PLAYING"; CameraRig.Initialized = false; ShowNotice(Definition.Name);
    }
    private void ClearMission()
    {
        foreach (var child in GetChildren())
            if (child is EnemyJet or GuidedMissile or HostileMissile or EnemyBolt or MissionTarget or TrainingCourse)
            { if (child is CollisionObject3D collider) collider.CollisionLayer = 0; child.QueueFree(); }
        _region?.QueueFree(); _region = null; Course = null; Objective = null; Enemies.Clear(); GroundTargets.Clear();
        Seeker.Reset(); Combat.Reset(); CameraRig.ClearShake(); Player.ResetFlight(); Player.Visual.Visible = !CameraRig.FirstPerson;
        Kills = _spawnIndex = 0; _spawnAfter = -1; _launchTime = _crashClock = 0; MissionActive = _returning = _takeoffReady = false; Warning = CrashReason = "";
    }
    private void ActivateMission()
    {
        MissionActive = true; ShowNotice("MISSION ACTIVE / 작전 시작");
        if (Definition.Kind is MissionKind.Defend or MissionKind.Escort)
        {
            Objective = new() { Hp = 400, Mobile = Definition.Kind == MissionKind.Escort, Label = Definition.Kind == MissionKind.Escort ? "TRANSPORT" : "BASE" };
            Objective.Position = Player.Position + new Vector3(250, 0, -550); Objective.Position = new(Objective.Position.X, Objective.Mobile ? 450 : 30, Objective.Position.Z);
            Objective.Destroyed += TargetDestroyed; AddChild(Objective);
        }
        if (Definition.Kind is MissionKind.Strike or MissionKind.Finale)
        {
            var count = Definition.Kind == MissionKind.Finale ? 3 : 2 + StageNumber % 2;
            for (var i = 0; i < count; i++)
            {
                var target = new MissionTarget { Hostile = true, Label = $"SAM {i + 1}", Player = Player, Position = new(-200 + 200 * i, 45, -2200 - 650 * i) };
                target.Destroyed += TargetDestroyed; target.Struck += () => EnemyHitEvent++; GroundTargets.Add(target); AddChild(target);
            }
            _region = new(); AddChild(_region); Airfield.Scenery(_region, [new(0, 500, -2200), new(0, 500, -2850), new(0, 500, -3500)], StageNumber >= 8 ? "CITY" : "CANYON");
        }
        SpawnWave();
    }
    private void TargetDestroyed(MissionTarget target)
    {
        Explode(target.GlobalPosition);
        if (target.Hostile) { GroundTargets.Remove(target); CheckSuccess(); }
        else { CrashReason = target.Mobile ? "수송기 파괴 / 임무 실패" : "기지 파괴 / 임무 실패"; Finish("FAILED"); }
    }
    private void CheckSuccess()
    {
        if (Mode != FlightMode.Combat || Definition.Kind == MissionKind.Survival || Kills < Definition.Targets || GroundTargets.Count > 0) return;
        if (Definition.Kind == MissionKind.Finale) { _returning = true; Phase = "RETURN"; ShowNotice("RETURN TO BASE / 활주로에 착륙 후 정지하세요"); }
        else Finish("VICTORY");
    }
    private void SpawnWave()
    {
        while (Enemies.Count < Definition.Simultaneous && _spawnIndex < Definition.Targets) SpawnEnemy();
    }
    private void SpawnEnemy()
    {
        Vector3 position = Player.Position + Player.GlobalBasis.X * 700; var camera = CameraRig.Camera;
        for (var attempt = 0; attempt < 64; attempt++)
        {
            var bearing = _random.RandfRange(-Mathf.Pi, Mathf.Pi); var range = _random.RandfRange(320, 550);
            var candidate = Player.Position + new Vector3(Mathf.Sin(bearing) * range, 0, Mathf.Cos(bearing) * range); candidate.Y = _random.RandfRange(450, 850);
            if ((-camera.GlobalBasis.Z).Dot((candidate - camera.GlobalPosition).Normalized()) > Mathf.Cos(Mathf.DegToRad(FlightConfig.LockAngleDegrees + 5))) continue;
            if (Enemies.Any(e => e.Position.DistanceTo(candidate) < 80)) continue; position = candidate; break;
        }
        var enemy = new EnemyJet
        {
            Position = position,
            Callsign = $"BANDIT {++_spawnIndex:00}",
            AttackDamage = Definition.Damage,
            FireInterval = Definition.Interval * 2,
            FlightSpeed = Definition.Speed * .5f,
            ChaseSpeed = (Definition.Speed + 10) * .5f,
            GraceSeconds = Definition.Grace,
            AttackCooldown = 2,
            MissileCooldown = FlightConfig.EnemyMissileDelay,
            MissilesEnabled = StageNumber >= 2,
            Objective = _spawnIndex % 2 == 0 ? Objective : null,
            Hp = StageNumber >= 9 && _spawnIndex % 3 == 0 ? 300 : 100
        };
        enemy.Destroyed += EnemyDestroyed; enemy.Struck += () => EnemyHitEvent++; Enemies.Add(enemy); AddChild(enemy);
    }
    private void EnemyDestroyed(EnemyJet enemy)
    {
        if (State != "PLAYING") return; Kills++; Explode(enemy.GlobalPosition); Enemies.Remove(enemy); Seeker.Reset(); ShowNotice("SPLASH / TARGET DESTROYED");
        if (Enemies.Count == 0) _spawnAfter = 2; CheckSuccess();
    }
    private void RemoveCrashed(EnemyJet enemy)
    {
        if (!enemy.Alive) return; Explode(enemy.GlobalPosition); enemy.Crash(); Enemies.Remove(enemy); _spawnIndex--; if (Enemies.Count == 0) _spawnAfter = 2;
    }
    private void StepEnemies(float dt, Vector3 oldPlayer)
    {
        var old = Enemies.ToDictionary(e => e, e => e.GlobalPosition);
        foreach (var enemy in Enemies.ToArray())
        {
            enemy.Step(dt, Player);
            if (CombatMath.Ray(this, old[enemy], enemy.GlobalPosition).Count > 0) { RemoveCrashed(enemy); continue; }
            if (CombatMath.Closest(old[enemy] - oldPlayer, enemy.GlobalPosition - Player.GlobalPosition, Vector3.Zero).Length() < FlightConfig.CollisionRadius + 4)
            { RemoveCrashed(enemy); BeginCrash("적 기체와 충돌했습니다"); return; }
        }
        var live = Enemies.ToArray();
        for (var i = 0; i < live.Length; i++) for (var j = i + 1; j < live.Length; j++)
            if (live[i].Alive && live[j].Alive && CombatMath.Closest(old[live[i]] - old[live[j]], live[i].GlobalPosition - live[j].GlobalPosition, Vector3.Zero).Length() < 8)
            { RemoveCrashed(live[i]); RemoveCrashed(live[j]); }
    }
    public void TogglePause()
    {
        if (State == "PLAYING") Finish("PAUSED");
        else if (State == "PAUSED") { State = InputSource.UsePi && !InputSource.Tcp.IsLive ? "WAITING" : "PLAYING"; GetTree().Paused = State != "PLAYING"; Seeker.Reset(); }
    }
    public void Restart() { if (State != "MENU") StartMode(Mode, StageNumber); }
    public void NextStage() { if (State == "VICTORY" && StageNumber < 10) StartMode(Mode, StageNumber + 1); }
    public void ReturnMenu() { GetTree().Paused = false; ClearMission(); Finish("MENU"); }
    public void ExitGame() { GetTree().Paused = false; GetTree().Quit(); }
    public void ShowNotice(string text) { Notice = text; _noticeTime = 3.5f; }
    private void Finish(string value)
    {
        if (value == "VICTORY" && State != "VICTORY" && !Progress.Record(Mode, StageNumber, Mode == FlightMode.Training ? Course!.Grade : "CLEAR")) GD.PushWarning(Progress.SaveError);
        State = value; Seeker.Reset(); GetTree().Paused = true;
    }
    private void UpdateWarning()
    {
        Warning = Player.Position.Y >= FlightConfig.HighWarning ? "고도가 너무 높습니다\n고도를 낮추세요" : Player.Hp <= FlightConfig.WarningHp ? "기체 손상이 심합니다" : "";
        if (Warning == "" && !Player.Grounded && Phase is not ("TAKEOFF" or "LANDING" or "RETURN" or "LANDED") && Player.Position.Y <= FlightConfig.LowWarning)
            Warning = "고도가 너무 낮습니다\n기수를 올리세요";
        if (Warning == "" && GetChildren().OfType<HostileMissile>().Any(m => m.Tracking && m.Position.DistanceTo(Player.Position) < 700)) Warning = "MISSILE INBOUND\n급선회로 미사일을 회피하세요";
    }
    private bool CheckLanding(Vector3 previous)
    {
        if (Player.Grounded || previous.Y < 22 || Player.Position.Y > 22 || Player.VerticalSpeed >= 0 || !Airfield.Contains(Player.Position)) return false;
        if (!Player.GearDown || Player.Gear.Extension < .95f) BeginCrash("랜딩기어가 전개되지 않았습니다");
        else if (Player.Speed > 42 || Math.Abs(Player.VerticalSpeed) > 8 || Math.Abs(Mathf.RadToDeg(Player.Bank)) > 10 || Math.Abs(Mathf.RadToDeg(Player.Pitch)) > 12) BeginCrash("착륙 충격으로 기체가 파손되었습니다");
        else { Player.Land(); Phase = "LANDED"; ShowNotice("LANDED / 출력을 내려 완전히 정지하세요"); }
        return true;
    }
    public void BeginCrash(string reason, bool water = false)
    {
        if (State == "CRASHING") return; State = "CRASHING"; GetTree().Paused = false; _crashClock = 0; CrashReason = reason; _waterCrash = water; Seeker.Reset();
        if (CameraRig.FirstPerson) CameraRig.Toggle(Player);
        foreach (var child in GetChildren()) if (child is GuidedMissile or HostileMissile or EnemyBolt or MissionTarget) child.SetPhysicsProcess(false);
        if (!water) { Explode(Player.Position); Player.Visual.Visible = false; }
        else
        {
            var ripple = new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 2, OuterRadius = 3 }, Position = new(Player.Position.X, .2f, Player.Position.Z), MaterialOverride = JetVisual.Material(new("c3d7de")) }; AddChild(ripple);
            var tween = ripple.CreateTween(); tween.TweenProperty(ripple, "scale", Vector3.One * 8, .8); tween.TweenCallback(Callable.From(ripple.QueueFree));
        }
    }
    public void Explode(Vector3 position)
    {
        var flash = new MeshInstance3D { Mesh = new SphereMesh { Radius = 3.5f, Height = 7 }, Position = position, MaterialOverride = JetVisual.Material(new("ff742b"), .35f) }; AddChild(flash);
        var tween = flash.CreateTween(); tween.TweenProperty(flash, "scale", Vector3.One * 2.5f, .2); tween.TweenProperty(flash, "scale", Vector3.One * .01f, .7); tween.TweenCallback(Callable.From(flash.QueueFree));
        for (var i = 0; i < 5; i++)
        {
            var mat = JetVisual.Material(new(.18f, .2f, .22f, .65f)); mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            var smoke = new MeshInstance3D { Mesh = new SphereMesh { Radius = 1.7f, Height = 3.4f }, Position = position + new Vector3(Mathf.Cos(i * 1.5f) * 3, 1, Mathf.Sin(i * 1.5f) * 3), MaterialOverride = mat }; AddChild(smoke);
            var fade = smoke.CreateTween().SetParallel(); fade.TweenProperty(smoke, "scale", Vector3.One * 2.5f, 1.3); fade.TweenProperty(smoke, "position:y", smoke.Position.Y + 8, 1.3); fade.TweenProperty(mat, "albedo_color:a", 0, 1.3); fade.Chain().TweenCallback(Callable.From(smoke.QueueFree));
        }
        for (var i = 0; i < 8; i++)
        {
            var debris = JetVisual.Box(this, new(.5f, .3f, 1.1f), position, new("63717c")); var flight = debris.CreateTween().SetParallel();
            flight.TweenProperty(debris, "position", position + new Vector3(Mathf.Cos(i * 1.3f) * 12, 6 + Mathf.Sin(i) * 4, Mathf.Sin(i * 1.3f) * 12), 1.1); flight.TweenProperty(debris, "rotation", new Vector3(i, 2 * i, 3 * i), 1.1); flight.Chain().TweenCallback(Callable.From(debris.QueueFree));
        }
    }
    public override void _PhysicsProcess(double delta)
    {
        var dt = (float)delta; var controls = InputSource.Sample();
        if (Input.IsActionJustPressed("restart_game")) Restart(); if (Input.IsActionJustPressed("pause_game")) TogglePause();
        if (State == "PLAYING" && InputSource.UsePi && !InputSource.Tcp.IsLive) Finish("WAITING");
        if (State == "WAITING" && (!InputSource.UsePi || InputSource.Tcp.IsLive)) { State = "PLAYING"; GetTree().Paused = false; Seeker.Reset(); }
        if (State == "CRASHING")
        {
            var before = _crashClock; _crashClock += dt;
            if (_waterCrash) { Player.Position += new Vector3(0, -8, -12) * dt; Player.RotateZ(.8f * dt); if (before < .65f && _crashClock >= .65f) { Explode(Player.Position); Player.Visual.Visible = false; } }
            CameraRig.Step(dt, Player); CameraRig.Position = new(CameraRig.Position.X, Math.Max(4, CameraRig.Position.Y), CameraRig.Position.Z); if (_crashClock >= 2) Finish("FAILED");
        }
        else if (State == "PLAYING") StepPlaying(dt, controls);
        _stateTimer -= dt;
        if (_stateTimer <= 0) { _stateTimer = .1f; InputSource.Tcp.QueueState(State, State == "PLAYING" && Warning != "", State == "PLAYING" && Seeker.Locked, State == "PLAYING" ? Seeker.Progress : 0, PlayerHitEvent, EnemyHitEvent, Player.Hp, State == "PLAYING" && Mode == FlightMode.Combat && MissionActive && Combat.Cooldown <= 0); }
    }
    private void StepPlaying(float dt, PerfectPilot.Networking.FlightControls controls)
    {
        if (Mode == FlightMode.Training || MissionActive) Remaining -= dt; else _launchTime += dt;
        _noticeTime -= dt; if (_noticeTime <= 0) Notice = ""; if (Input.IsActionJustPressed("debug_damage")) Player.TakeDamage(25);
        var previous = Player.Position;
        if (controls.Gear) ShowNotice(Player.ToggleGear() ? Player.GearDown ? "GEAR DOWN / 랜딩기어 전개" : "GEAR UP / 랜딩기어 수납" : "지상에서는 랜딩기어를 수납할 수 없습니다");
        Player.Step(dt, controls);
        if (Phase == "TAKEOFF" && Player.Position.Y > 420) Phase = "FLIGHT";
        if (!_takeoffReady && Player.Grounded && Player.Speed >= FlightConfig.TakeoffSpeed) { _takeoffReady = true; ShowNotice("TAKEOFF READY / 기수를 올려 이륙하세요"); }
        if (Mode == FlightMode.Combat && !MissionActive && !Player.Grounded && Player.Position.Z < Airfield.NorthEnd) ActivateMission();
        if (controls.Camera) { CameraRig.Toggle(Player); Seeker.Reset(); }
        CameraRig.Step(dt, Player); UpdateWarning();
        var terrain = CombatMath.Ray(this, previous, Player.Position).Count > 0; var landed = CheckLanding(previous);
        if (Player.Grounded) { terrain = false; if (!Airfield.Contains(Player.Position)) BeginCrash("활주로를 벗어났습니다"); }
        if (landed) terrain = false;
        if (State != "PLAYING") return;
        if (Player.Grounded && Player.Speed < 1 && (Mode == FlightMode.Training && StageNumber == 2 && Phase == "LANDED" || _returning)) { Finish("VICTORY"); return; }
        if (Player.Position.Y > FlightConfig.Ceiling) { BeginCrash("최대 고도를 초과했습니다"); return; }
        if (Player.Position.Y <= 0) { BeginCrash("해수면과 충돌했습니다", true); return; }
        if (terrain) { BeginCrash("지형과 충돌했습니다"); return; }
        if (Player.Hp <= 0) { BeginCrash("기체가 파괴되었습니다"); return; }
        if (Remaining <= 0 || _launchTime >= 120) { Finish(Definition.Kind == MissionKind.Survival && MissionActive ? "VICTORY" : "FAILED"); return; }
        if (Mode == FlightMode.Training)
        {
            if (controls.Missile) ShowNotice("TRAINING / 훈련 중에는 미사일을 사용할 수 없습니다");
            var oldIndex = Course!.Index; var complete = Course.Step(previous, Player.Position, dt, Warning != "");
            if (complete && (StageNumber == 1 || StageNumber != 2 && !Player.GearDown)) Finish("VICTORY");
            else if (Course.Index != oldIndex) ShowNotice($"CHECKPOINT {Course.Index} / {Course.Points.Count}");
        }
        else
        {
            if (CombatMath.Valid(Objective)) Objective!.StepMobile(dt); StepEnemies(dt, previous); if (State != "PLAYING") return;
            if (MissionActive) { Seeker.Update(CameraRig.Camera, Player, Enemies, dt); Combat.Step(dt, controls.Missile, Player, Seeker); }
            if (_spawnAfter >= 0) { _spawnAfter -= dt; if (_spawnAfter <= 0) { _spawnAfter = -1; SpawnWave(); } }
        }
    }
}
