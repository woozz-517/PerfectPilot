using Godot;
using PerfectPilot.Core;
using PerfectPilot.Combat;
using PerfectPilot.Missions;
namespace PerfectPilot.UI;

/// <summary>Gold/navy menus and shared telemetry for chase and cockpit views.</summary>
public partial class FlightHud : Control
{
    public required GameManager Game { get; init; }
    public bool SpeedEffectsEnabled { get; set; } = true;
    private readonly Color _gold = new("f2c57c"), _white = new("fff0d8"), _dim = new("a4aabd"), _orange = new("ffbd73");
    private readonly SystemFont _font = new() { FontNames = ["Malgun Gothic", "Noto Sans CJK KR", "sans-serif"] };
    private TextureRect _background = null!;
    private VBoxContainer _menu = null!, _stages = null!;
    private HBoxContainer _toolbar = null!;
    private Button _next = null!;
    private ConfirmationDialog _reset = null!;
    private AcceptDialog _settings = null!;
    private GridContainer _grid = null!;
    private Label _heading = null!;
    private Label _profile = null!, _saveError = null!;
    private FlightMode _stageMode;
    private bool _choosingStages;
    private float _clock;
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always; MouseFilter = MouseFilterEnum.Ignore; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var layer = new CanvasLayer(); Game.AddChild(layer); Reparent(layer);
        Theme = new Theme { DefaultFont = _font, DefaultFontSize = 16 };
        _background = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_background); _background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        if (ResourceLoader.Exists("res://assets/title-sunset-v3.4.png")) _background.Texture = GD.Load<Texture2D>("res://assets/title-sunset-v3.4.png");
        _menu = new VBoxContainer { Position = new(75, 100), CustomMinimumSize = new(470, 600) }; AddChild(_menu);
        Label(_menu, "FLIGHT OPERATIONS / C# EDITION", 18, _gold); Label(_menu, "PERFECT\nPILOT", 60, _white); Label(_menu, "퍼펙트 파일럿 / OWN THE SKY", 18, _gold);
        _profile = Label(_menu, "", 28, _gold);
        Button(_menu, "START / 출격 준비", () => ShowModes()); Button(_menu, "SETTINGS / 화면 설정", () => _settings.PopupCentered(new(440, 240))); Button(_menu, "EXIT / 게임 종료", Game.ExitGame);
        _stages = new VBoxContainer { Position = new(210, 120), CustomMinimumSize = new(1020, 570) }; AddChild(_stages); _heading = Label(_stages, "", 24, _white);
        _grid = new GridContainer { Columns = 2 }; _grid.AddThemeConstantOverride("h_separation", 12); _grid.AddThemeConstantOverride("v_separation", 8); _stages.AddChild(_grid);
        var actions = new HBoxContainer(); _stages.AddChild(actions); Button(actions, "BACK / 모드 선택", ShowModes); Button(actions, "EXIT / 게임 종료", Game.ExitGame); Button(actions, "RESET / 기록 초기화", () => _reset.PopupCentered(new(530, 180)));
        _toolbar = new HBoxContainer { Position = new(565, 25) }; AddChild(_toolbar); _toolbar.AddThemeConstantOverride("separation", 8);
        Button(_toolbar, "PAUSE / RESUME", Game.TogglePause); Button(_toolbar, "RESTART", Game.Restart); Button(_toolbar, "MODES", () => { Game.ReturnMenu(); _choosingStages = false; }); Button(_toolbar, "EXIT", Game.ExitGame); _next = Button(_toolbar, "NEXT STAGE", Game.NextStage);
        _reset = new ConfirmationDialog { Title = "스테이지 기록 초기화", DialogText = "메달·클리어 기록을 지웁니다.\n전체 스테이지는 계속 선택할 수 있습니다." }; AddChild(_reset);
        _reset.Confirmed += () => { if (!Game.Progress.Reset()) Game.ShowNotice(Game.Progress.SaveError); RefreshStages(); };
        _settings = new AcceptDialog { Title = "SETTINGS / 화면 설정" }; AddChild(_settings); var options = new VBoxContainer { CustomMinimumSize = new(370, 120) }; _settings.AddChild(options);
        var fullscreen = new CheckButton { Text = "전체 화면" }; options.AddChild(fullscreen); fullscreen.Toggled += on => DisplayServer.WindowSetMode(on ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
        var effects = new CheckButton { Text = "속도 바람선 효과", ButtonPressed = true }; options.AddChild(effects); effects.Toggled += on => SpeedEffectsEnabled = on;
        _saveError = Label(this, "", 16, _orange);
    }
    private Label Label(Node parent, string text, int size, Color color)
    { var label = new Label { Text = text }; label.AddThemeFontSizeOverride("font_size", size); label.AddThemeColorOverride("font_color", color); parent.AddChild(label); return label; }
    private Button Button(Node parent, string text, Action action)
    {
        var button = new Button { Text = text, FocusMode = FocusModeEnum.None }; button.Pressed += action; button.AddThemeColorOverride("font_color", _white);
        foreach (var kind in new[] { "normal", "hover", "pressed", "focus" })
        {
            var style = new StyleBoxFlat { BgColor = new(kind == "normal" ? "0b1122ed" : "3b2110f5"), BorderColor = kind == "normal" ? new("73543b") : _gold }; style.SetBorderWidthAll(1); style.SetCornerRadiusAll(4); style.ContentMarginLeft = style.ContentMarginRight = 12; style.ContentMarginTop = style.ContentMarginBottom = 10; button.AddThemeStyleboxOverride(kind, style);
        }
        parent.AddChild(button); return button;
    }
    private void ShowModes()
    {
        _choosingStages = true; _heading.Text = "SELECT MODE / 모드 선택"; foreach (var child in _grid.GetChildren()) { _grid.RemoveChild(child); child.QueueFree(); }
        Button(_grid, "FLIGHT SCHOOL / 조종 훈련", () => SelectMode(FlightMode.Training)).CustomMinimumSize = new(490, 90);
        Button(_grid, "COMBAT / 전투", () => SelectMode(FlightMode.Combat)).CustomMinimumSize = new(490, 90);
    }
    private void SelectMode(FlightMode mode) { _stageMode = mode; RefreshStages(); }
    public void PreviewStages(FlightMode mode) { _choosingStages = true; SelectMode(mode); }
    private void RefreshStages()
    {
        _heading.Text = (_stageMode == FlightMode.Training ? "조종 훈련" : "전투") + " / 스테이지 선택";
        foreach (var child in _grid.GetChildren()) { _grid.RemoveChild(child); child.QueueFree(); }
        for (var i = 1; i <= 10; i++)
        {
            var n = i; var data = StageCatalog.Create(_stageMode, n);
            var medal = Game.Progress.Medals.GetValueOrDefault($"{StageCatalog.Key(_stageMode)}-{n}", "");
            var details = _stageMode == FlightMode.Training ? $"링 {data.Points.Count}개 · 반경 {data.Radius:0.0}m · {data.Seconds:0}초" : $"{data.Kind} · 목표 {data.Targets} · {data.Seconds:0}초";
            if (_stageMode == FlightMode.Combat && data.Kind == MissionKind.Survival) details = $"미사일 회피 · {data.Seconds:0}초 생존";
            if (_stageMode == FlightMode.Training && n == 2) details = "바퀴 OFF 출발 → SW로 전개 → 착륙 · 180초";
            var button = Button(_grid, $"{n:00}  {StageCatalog.Label(n)}  {medal}\n{data.Name}\n{details}", () => Game.StartMode(_stageMode, n)); button.CustomMinimumSize = new(500, 78); button.AddThemeFontSizeOverride("font_size", 14); button.Disabled = !Game.Progress.Unlocked(_stageMode, n);
        }
    }
    public override void _Process(double delta)
    {
        _clock += (float)delta; _background.Visible = Game.State == "MENU"; _menu.Visible = Game.State == "MENU" && !_choosingStages; _stages.Visible = Game.State == "MENU" && _choosingStages;
        _toolbar.Visible = Game.State != "MENU"; _next.Visible = Game.State == "VICTORY" && Game.StageNumber < 10; QueueRedraw();
        var training = Game.Progress.HighestUnlocked(FlightMode.Training); var combat = Game.Progress.HighestUnlocked(FlightMode.Combat);
        _profile.Text = $"최고기록  {Math.Max(training, combat)} / 10\n훈련 {training}/10 · 전투 {combat}/10";
        _saveError.Text = Game.Progress.SaveError; _saveError.Visible = _saveError.Text != ""; _saveError.Position = new(30, Size.Y - 55);
    }
    private void Text(Vector2 position, string value, int size = 18, Color? color = null) => DrawString(_font, position, value, HorizontalAlignment.Left, -1, size, color ?? _white);
    private void Line(Vector2 a, Vector2 b, Color? color = null, float width = 1) => DrawLine(a, b, color ?? _dim, width, true);
    private void Panel(Rect2 rect) { DrawRect(rect, new Color(.025f, .035f, .075f, .86f)); Line(rect.Position, rect.Position + new Vector2(rect.Size.X, 0), _gold); }
    public override void _Draw()
    {
        if (Game.State == "MENU") return; var size = Size; var center = size * .5f; var p = Game.Player;
        if (SpeedEffectsEnabled && Game.State == "PLAYING") DrawSpeed(size);
        if (Game.CameraRig.FirstPerson) DrawCockpit(size);
        else
        {
            Panel(new(28, 26, 340, 86)); Text(new(46, 54), "PERFECT PILOT", 23); Text(new(46, 80), $"STAGE {Game.StageNumber:00} / {StageCatalog.Label(Game.StageNumber)}", 13, _gold); Text(new(46, 100), Game.InputSource.ConnectionLabel, 12, _dim);
            Panel(new(size.X - 284, 26, 256, 86)); Text(new(size.X - 264, 53), $"MISSION  {Math.Max(0, (int)Game.Remaining) / 60:00}:{Math.Max(0, (int)Game.Remaining) % 60:00}", 19);
            Text(new(size.X - 264, 80), GoalText(), 16, _gold); Text(new(size.X - 264, 100), "CHASE CAM", 12, _dim);
            Panel(new(28, center.Y - 47, 128, 106)); Text(new(44, center.Y - 12), "AIRSPEED", 12, _dim); Text(new(44, center.Y + 22), $"{p.DisplayedSpeed:0000}", 32); Text(new(44, center.Y + 44), "KM/H", 12, _gold);
            Panel(new(size.X - 170, center.Y - 47, 142, 106)); Text(new(size.X - 152, center.Y - 12), "ALTITUDE", 12, _dim); Text(new(size.X - 152, center.Y + 22), $"{p.Position.Y:000}", 32); Text(new(size.X - 152, center.Y + 44), "METERS", 12, _gold);
            Panel(new(28, size.Y - 147, 270, 91)); Text(new(46, size.Y - 119), $"AIRFRAME  {p.Hp:000}%", 17, p.Hp <= 30 ? _orange : _gold); DrawRect(new(46, size.Y - 105, 233 * p.Hp / 100f, 4), _gold); Text(new(46, size.Y - 78), $"BANK {Mathf.RadToDeg(p.Bank):+0;-0;0}  PITCH {Mathf.RadToDeg(p.Pitch):+0;-0;0}", 13, _dim);
            Panel(new(size.X - 338, size.Y - 147, 310, 91)); Text(new(size.X - 318, size.Y - 119), Game.Mode == FlightMode.Training ? "FLIGHT SCHOOL" : "MISSILE SYSTEM", 17); Text(new(size.X - 318, size.Y - 95), WeaponText(), 14, _gold); Text(new(size.X - 318, size.Y - 73), "GREEN / LOCK   RED / WARNING", 11, _dim);
        }
        DrawReticle(size); DrawTargets(size); DrawRadar(new(size.X - 128, 244), 70); Panel(new(size.X - 228, 128, 200, 35)); Text(new(size.X - 216, 152), "RADAR / 1.5 KM", 14, _gold);
        DrawGuidance(size);
        var gear = p.Gear.Extension is > .02f and < .98f ? "GEAR MOVING" : p.GearDown ? "GEAR DOWN" : "GEAR UP";
        Text(new(center.X - 110, size.Y - 200), gear + " / SW CLICK", 16, _gold); Text(new(center.X - 110, size.Y - 170), $"THROTTLE {p.Throttle * 100:000}%", 18, _gold); DrawRect(new(center.X - 110, size.Y - 159, 220 * p.Throttle, 4), _gold);
        if (Game.Notice != "") Text(new(center.X - 200, size.Y - 230), Game.Notice, 15, _gold);
        Text(new(30, size.Y - 23), Game.InputSource.UsePi ? "JOYSTICK PITCH / BANK · LEVER THROTTLE · B1 MISSILE · B2 CAMERA · SW GEAR" : "W/S PITCH · A/D BANK · E/Q THROTTLE · SPACE MISSILE · C CAMERA · G GEAR · ESC PAUSE · R RESTART", 13, _dim);
        if (Game.Warning != "" && Game.State == "PLAYING")
        {
            Panel(new(center.X - 275, 115, 550, 125)); Text(new(center.X - 100, 150), "WARNING", 36, new Color("ff8068"));
            var lines = Game.Warning.Split('\n'); for (var i = 0; i < lines.Length; i++) Text(new(center.X - 245, 185 + i * 28), lines[i], 22);
        }
        if (Game.State is not ("PLAYING" or "CRASHING"))
        {
            DrawRect(new(0, 0, size.X, size.Y), new Color(0, 0, 0, .45f)); Panel(new(center.X - 280, center.Y - 90, 560, 180));
            Text(new(center.X - 240, center.Y - 35), Game.State switch { "VICTORY" => "MISSION COMPLETE", "FAILED" => "MISSION FAILED", "WAITING" => "CONTROLLER DISCONNECTED", _ => "PAUSED" }, 30, _gold);
            Text(new(center.X - 240, center.Y + 10), Game.State == "WAITING" ? "조종기 연결을 기다립니다" : Game.State == "FAILED" ? Game.CrashReason : "상단 버튼으로 재시작하거나 모드를 선택하세요", 17);
        }
    }
    private string GoalText() => Game.Mode == FlightMode.Training ? $"RINGS {Game.Course?.Index ?? 0:00} / {Game.Course?.Points.Count ?? 0:00}" : Game.Definition.Kind == MissionKind.Survival ? $"SURVIVE / SPLASH {Game.Kills:00}" : $"CONFIRMED {Game.Kills:00} / {Game.Definition.Targets:00}";
    private void DrawGuidance(Vector2 size)
    {
        var center = size * .5f; var p = Game.Player;
        var instruction = p.Grounded ? (Game.Phase == "LANDED" ? "LANDED / 출력을 내려 정지하세요" : p.Speed >= FlightConfig.TakeoffSpeed ? "TAKEOFF READY / 이륙 가능 · 뒤로 당기세요" : "TAKEOFF / 출력을 올려 400km/h에서 이륙") :
            Game.Phase is "LANDING" or "RETURN" ? "APPROACH / 바퀴 ON · 속도467km/h 이하" : "AUTO LEVEL / 중립으로 놓으면 수평 복귀";
        if (Game.Mode == FlightMode.Training && Game.StageNumber == 1 && !p.Grounded) instruction = "이륙 훈련 / 링 3개 통과하면 합격 · 바퀴 수납은 선택";
        if (Game.Mode == FlightMode.Training && Game.StageNumber == 2 && !p.GearDown) instruction = "LANDING CHECK / SW를 눌러 랜딩기어를 내리세요";
        Text(new(center.X - 225, 105), instruction, 14, _gold);
        if (Game.Mode == FlightMode.Combat)
        {
            var objective = $"{Game.Definition.Name} / {Math.Max(0, (int)Game.Remaining)}초";
            if (CombatMath.Valid(Game.Objective)) objective += $" / 보호 대상 HP {Game.Objective!.Hp}";
            if (Game.GroundTargets.Count > 0) objective += $" / 지상 목표 {Game.GroundTargets.Count}";
            Text(new(center.X - 220, 135), objective, 14, _orange);
        }
        if (Game.Phase == "RETURN" || Game.Mode == FlightMode.Training && Game.StageNumber == 2) Text(new(center.X - 150, 230), "RUNWAY / 방향000 · 중심선 X=0", 14, _gold);
        if (Game.Mode == FlightMode.Training && Game.Course is { } course && Game.State == "PLAYING" && course.Index < course.Points.Count)
        {
            var target = course.Target; Text(new(center.X - 180, 135), $"NEXT RING {course.Index + 1} / {course.Points.Count} · ALT {target.Y:000}m · {p.Position.DistanceTo(target):000}m", 15, _gold);
            var camera = Game.CameraRig.Camera;
            if (camera.IsPositionBehind(target)) Text(new(center.X - 150, 230), "다음 링을 향해 선회하세요", 17, _orange);
            else
            {
                var point = camera.UnprojectPosition(target);
                if (point.X > 150 && point.X < size.X - 150 && point.Y > 150 && point.Y < size.Y - 190) Text(point + new Vector2(35, -10), $"CHECKPOINT {course.Index + 1}", 15, _gold);
            }
        }
    }
    private string WeaponText() => Game.Mode == FlightMode.Training ? "TRAINING / SAFE" : Game.Combat.Cooldown > 0 ? $"RELOAD {Game.Combat.Cooldown:0.0} SEC" : Game.Seeker.Locked ? "GUIDED READY" : "UNGUIDED READY";
    private void DrawSpeed(Vector2 size)
    {
        var strength = Math.Clamp((Game.Player.Speed - FlightConfig.MinSpeed) / (FlightConfig.MaxSpeed - FlightConfig.MinSpeed), 0, 1); if (strength < .15f) return;
        for (var i = 0; i < 48; i++)
        {
            var angle = Mathf.Tau * i / 48 + .09f * Mathf.Sin(i * 3); var phase = Mathf.PosMod(_clock * (.9f + strength * 2) + i * .137f, 1);
            var direction = new Vector2(Mathf.Cos(angle) * size.X * .5f, Mathf.Sin(angle) * size.Y * .5f); var start = size * .5f + direction * (.55f + phase * .5f);
            Line(start, start + direction * (.025f + strength * .15f), new Color(.8f, .94f, 1, .08f + strength * .24f), 1 + strength * 1.5f);
        }
    }
    private void DrawReticle(Vector2 size)
    {
        var center = size * .5f; var radius = size.Y * .5f * Mathf.Tan(Mathf.DegToRad(FlightConfig.LockAngleDegrees)) / Mathf.Tan(Mathf.DegToRad(Game.CameraRig.Camera.Fov * .5f));
        var color = Game.Seeker.Locked ? _gold : Game.Seeker.Target != null ? _orange : _dim;
        if (Game.Mode == FlightMode.Combat) DrawArc(center, radius, 0, Mathf.Tau, 72, new Color(color, .45f), 1, true);
        Line(center + new Vector2(-22, 0), center + new Vector2(-8, 0), _white, 1.5f); Line(center + new Vector2(8, 0), center + new Vector2(22, 0), _white, 1.5f); DrawCircle(center, 2, _white);
        if (Game.Seeker.Progress > 0) DrawArc(center, radius + 5, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * Game.Seeker.Progress, 72, color, 3, true);
        var label = Game.Mode == FlightMode.Training ? "FLIGHT SCHOOL / CROSS THE GOLD RING" : Game.Seeker.Locked ? "LOCKED / BUTTON 1: MISSILE" : Game.Seeker.Target != null ? $"ACQUIRING {Game.Seeker.Elapsed:0.0} / 2.0 SEC" : "BUTTON 1: STRAIGHT MISSILE / CENTER TARGET TO LOCK";
        Text(center + new Vector2(-_font.GetStringSize(label, HorizontalAlignment.Left, -1, 14).X / 2, -radius - 22), label, 14, color);
    }
    private void DrawTargets(Vector2 size)
    {
        var camera = Game.CameraRig.Camera;
        foreach (var enemy in Game.Enemies.Where(e => CombatMath.Valid(e) && e.Alive)) Mark(enemy.GlobalPosition, enemy.Callsign, _orange);
        foreach (var target in Game.GroundTargets.Where(CombatMath.Valid)) Mark(target.GlobalPosition, $"{target.Label} / HP {target.Hp}", new("ff805c"));
        if (CombatMath.Valid(Game.Objective)) Mark(Game.Objective!.GlobalPosition, Game.Objective.Label, new("80becf"));
        void Mark(Vector3 position, string label, Color color)
        {
            if (camera.IsPositionBehind(position)) return; var point = camera.UnprojectPosition(position); if (point.X < 28 || point.X > size.X - 28 || point.Y < 115 || point.Y > size.Y - 175) return;
            DrawRect(new(point - new Vector2(18, 18), new(36, 36)), color, false, 1.5f); Text(point + new Vector2(25, -5), label, 12, color); Text(point + new Vector2(25, 13), $"{Game.Player.GlobalPosition.DistanceTo(position):000} M", 12, _dim);
        }
    }
    private void DrawRadar(Vector2 center, float radius)
    {
        DrawCircle(center, radius, new Color(.02f, .08f, .1f, .92f)); DrawArc(center, radius, 0, Mathf.Tau, 64, _dim, 1, true); DrawArc(center, radius * .5f, 0, Mathf.Tau, 48, _dim, 1, true); Line(center - new Vector2(radius, 0), center + new Vector2(radius, 0)); Line(center - new Vector2(0, radius), center + new Vector2(0, radius)); DrawCircle(center, 3, _white);
        foreach (var enemy in Game.Enemies.Where(e => CombatMath.Valid(e) && e.Alive)) Dot(enemy.Position, _orange, 3);
        foreach (var target in Game.GroundTargets.Where(CombatMath.Valid)) Dot(target.Position, new("ff805c"), 4);
        if (CombatMath.Valid(Game.Objective)) Dot(Game.Objective!.Position, new("80becf"), 4);
        foreach (var missile in Game.GetChildren().OfType<HostileMissile>()) Dot(missile.Position, new("ff5040"), 2);
        if (Game.Course is { } course)
            for (var i = course.Index; i < course.Points.Count; i++)
            {
                var point = Project(course.Points[i]); if (point.Length() > radius - 4) point = point.Normalized() * (radius - 4); DrawArc(center + point, i == course.Index ? 5 : 3, 0, Mathf.Tau, 20, i == course.Index ? _gold : _dim, 1, true);
            }
        Vector2 Project(Vector3 position) { var local = Basis.FromEuler(new(0, Game.Player.Yaw, 0)).Inverse() * (position - Game.Player.Position); return new Vector2(local.X, local.Z) / FlightConfig.RadarRange * radius; }
        void Dot(Vector3 position, Color color, float r) { var point = Project(position); if (point.Length() <= radius) DrawCircle(center + point, r, color); }
    }
    private void DrawCockpit(Vector2 size)
    {
        var w = size.X; var h = size.Y; var center = size * .5f; var player = Game.Player; var frame = new Color("111b22");
        DrawColoredPolygon([new(0, 0), new(w * .065f, 0), new(w * .16f, h * .68f), new(w * .11f, h), new(0, h)], frame);
        DrawColoredPolygon([new(w, 0), new(w * .935f, 0), new(w * .84f, h * .68f), new(w * .89f, h), new(w, h)], frame);
        Line(new(w * .065f, 0), new(w * .16f, h * .68f), new("4e5e67"), 5); Line(new(w * .935f, 0), new(w * .84f, h * .68f), new("4e5e67"), 5);
        Line(center + new Vector2(-105, 0), center + new Vector2(-20, 0), _gold, 1.5f); Line(center + new Vector2(20, 0), center + new Vector2(105, 0), _gold, 1.5f);
        for (var angle = -80; angle <= 80; angle += 10)
        {
            if (angle == 0) continue; var shift = (Mathf.RadToDeg(player.Pitch) - angle) * h * .009f; if (Math.Abs(shift) > h * .23f) continue;
            foreach (var side in new[] { -1, 1 })
            {
                var a = center + new Vector2(side * 25, shift).Rotated(-player.Bank); var b = center + new Vector2(side * 72, shift).Rotated(-player.Bank);
                Line(a, b, _gold); Line(b, b + new Vector2(0, angle > 0 ? 8 : -8).Rotated(-player.Bank), _gold); Text(center + new Vector2(side * 86, shift + 4).Rotated(-player.Bank), angle.ToString(), 11, _gold);
            }
        }
        var heading = Mathf.PosMod(-Mathf.RadToDeg(player.Yaw), 360);
        for (var offset = -30; offset <= 30; offset += 10) { var x = center.X + offset * 5; Line(new(x, h * .19f), new(x, h * .19f + 8), _gold); Text(new(x - 12, h * .19f - 7), $"{Mathf.PosMod(heading + offset, 360):000}", 11, _gold); }
        Text(new(w * .18f, h * .115f), "PERFECT PILOT / F-22", 13, _gold); Text(new(w * .18f, h * .145f), $"STAGE {Game.StageNumber:00} / {StageCatalog.Label(Game.StageNumber)}", 13, _gold);
        Text(new(w * .27f, h * .37f), "IAS", 12, _gold); Text(new(w * .27f, h * .41f), $"{player.DisplayedSpeed:0000}", 26, _gold); Text(new(w * .27f, h * .44f), "KM/H", 11, _gold);
        Text(new(w * .7f, h * .37f), "ALT", 12, _gold); Text(new(w * .7f, h * .41f), $"{player.Position.Y:000}", 26, _gold); Text(new(w * .7f, h * .44f), "METERS", 11, _gold);
        DrawColoredPolygon([new(0, h), new(w * .1f, h * .81f), new(w * .3f, h * .75f), new(w * .7f, h * .75f), new(w * .9f, h * .81f), new(w, h)], frame);
        var left = new Rect2(w * .15f, h * .8f, w * .24f, h * .16f); var right = new Rect2(w * .61f, h * .8f, w * .24f, h * .16f); Panel(left); Panel(right);
        Text(left.Position + new Vector2(15, 25), "TACTICAL / RADAR", 12, _gold); Text(left.Position + new Vector2(15, 55), GoalText(), 14, _gold); Text(left.Position + new Vector2(15, 84), $"{Math.Max(0, (int)Game.Remaining) / 60:00}:{Math.Max(0, (int)Game.Remaining) % 60:00}", 18, _gold);
        DrawRadar(left.Position + new Vector2(left.Size.X * .75f, left.Size.Y * .6f), left.Size.Y * .3f);
        Text(right.Position + new Vector2(15, 25), "STORES / AIRFRAME", 12, _gold); Text(right.Position + new Vector2(15, 55), WeaponText(), 15, _gold); Text(right.Position + new Vector2(15, 84), $"AIRFRAME {player.Hp:000}%", 15, _gold);
        var attitude = new Vector2(w * .5f, h * .865f); var radius = h * .055f; DrawCircle(attitude, radius + 5, new("39454e")); DrawCircle(attitude, radius, new("1e3749"));
        var lift = Math.Clamp(player.Pitch * radius, -radius * .7f, radius * .7f); Line(attitude + new Vector2(-radius * .85f, lift).Rotated(-player.Bank), attitude + new Vector2(radius * .85f, lift).Rotated(-player.Bank), _orange, 2); Line(attitude - new Vector2(22, 0), attitude + new Vector2(22, 0), _gold, 2);
    }
}
