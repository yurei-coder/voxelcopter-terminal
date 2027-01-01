using VoxelCopter.Campaign;
using VoxelCopter.Entities;
using VoxelCopter.Input;
using VoxelCopter.Missions;
using VoxelCopter.Rendering;
using VoxelCopter.World;

namespace VoxelCopter.Game;

public enum Screen
{
    Title,
    Help,
    Campaign,
    Briefing,
    Play,
    Pause,
    Debrief,
    Upgrades
}

public sealed class GameApp
{
    private readonly string _contentRoot;
    private readonly CampaignDef _campaignDef;
    private readonly Dictionary<string, MissionDef> _missions;
    private CampaignState _campaign;
    private readonly VoxelSpaceRenderer _space = new();
    private readonly VoxelSpaceCamera _camera = new();
    private readonly InputState _input = new();
    private readonly IKeyboardBackend _keys = Keyboard.CreateBackend();
    private bool _showInputDebug = true;
    private FrameBuffer _fb;
    private CellBuffer _cells;
    private Screen _screen = Screen.Title;
    private int _menuIndex;
    private int _campaignIndex;
    private string _selectedMission = "";
    private MissionRuntime? _runtime;
    private Vec3 _camSmooth;
    private float _time;
    private float _cursorHideAt;
    private HeightmapTerrain? _attract;
    private float _attractYaw;
    private string _toast = "";
    private float _toastTime;
    private bool _running = true;
    private bool _lastSuccess;
    private readonly string _savePath;

    public GameApp(string contentRoot, string? savePath = null)
    {
        _contentRoot = contentRoot;
        _savePath = savePath ?? SaveSystem.DefaultPath();
        _campaignDef = MissionLoader.LoadCampaign(contentRoot);
        _missions = MissionLoader.LoadAllMissions(contentRoot).ToDictionary(m => m.Id, StringComparer.Ordinal);
        _campaign = SaveSystem.LoadOrNew(_campaignDef, _savePath);
        _fb = new FrameBuffer(80, 48);
        _cells = new CellBuffer(80, 24);
        _attract = TerrainGenerator.GenerateAttract();
        _selectedMission = _campaignDef.StartMission;
    }

    public void Run()
    {
        using var term = new TerminalDisplay();
        try
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            double last = clock.Elapsed.TotalSeconds;
            Console.CancelKeyPress += (_, e) => { e.Cancel = true; _running = false; };

            while (_running)
            {
                double now = clock.Elapsed.TotalSeconds;
                float dt = (float)Math.Clamp(now - last, 0, 0.05);
                last = now;
                _time += dt;

                if (term.QuerySize())
                {
                    _fb.Resize(term.Columns, term.Rows * 2);
                    _cells.Resize(term.Columns, term.Rows);
                }
                else if (_fb.Width != term.Columns || _fb.Height != term.Rows * 2)
                {
                    _fb.Resize(term.Columns, term.Rows * 2);
                    _cells.Resize(term.Columns, term.Rows);
                }

                Keyboard.Poll(_input, _keys);
                if (_input.ToggleDebug) _showInputDebug = !_showInputDebug;
                if (_input.Help && _screen is Screen.Title or Screen.Campaign or Screen.Play or Screen.Pause)
                    _screen = _screen == Screen.Help ? Screen.Title : Screen.Help;

                Update(dt);
                Draw();
                _cells.FromFrame(_fb);
                OverlayUi();
                // The old console shows the cursor again after a resize.
                if ((_time - _cursorHideAt) > 1.5f)
                {
                    term.HideCursor();
                    _cursorHideAt = _time;
                }
                term.Present(_cells);

                int sleep = 16 - (int)((clock.Elapsed.TotalSeconds - now) * 1000);
                if (sleep > 0) Thread.Sleep(sleep);
            }
        }
        finally
        {
            SaveSystem.Save(_campaign, _savePath);
        }
    }

    public FrameBuffer Capture(Screen screen, int width, int height, string? missionId = null)
    {
        _fb.Resize(width, height);
        _cells.Resize(width, height / 2);
        _screen = screen;
        if (missionId != null)
        {
            _selectedMission = missionId;
            if (screen is Screen.Play or Screen.Pause or Screen.Debrief)
                StartMission(missionId, headless: true);
        }
        if (_runtime != null)
        {
            var lift = new InputState { CollectiveUp = true };
            for (int i = 0; i < 50; i++)
                _runtime.Tick(1f / 30f, lift);
        }
        Draw();
        _cells.FromFrame(_fb);
        OverlayUi();
        _cells.Rasterize(_fb);
        return _fb;
    }

    public CellBuffer Cells => _cells;

    private void Update(float dt)
    {
        if (_toastTime > 0) _toastTime -= dt;
        switch (_screen)
        {
            case Screen.Title:
                _attractYaw += dt * 0.25f;
                if (_input.Confirm) { _screen = Screen.Campaign; _campaignIndex = FirstUnlockedIndex(); }
                if (_input.Cancel) _running = false;
                if (_input.Typed == 'n')
                {
                    _campaign = new CampaignState(_campaignDef);
                    SaveSystem.Save(_campaign, _savePath);
                    Toast("New campaign started.");
                }
                break;
            case Screen.Help:
                if (_input.Cancel || _input.Confirm) _screen = Screen.Title;
                break;
            case Screen.Campaign:
                UpdateCampaign();
                break;
            case Screen.Briefing:
                if (_input.Confirm) StartMission(_selectedMission, headless: false);
                if (_input.Cancel) _screen = Screen.Campaign;
                break;
            case Screen.Play:
                if (_runtime == null) { _screen = Screen.Campaign; break; }
                if (_input.Pause) { _screen = Screen.Pause; break; }
                _runtime.Tick(dt, _input);
                if (_runtime.Outcome != MissionOutcome.Running)
                {
                    _lastSuccess = _runtime.Outcome == MissionOutcome.Success;
                    if (_lastSuccess)
                    {
                        _campaign.CompleteMission(_runtime.Def.Id, _runtime.Score, _runtime.Def.Reward);
                        SaveSystem.Save(_campaign, _savePath);
                    }
                    _screen = Screen.Debrief;
                }
                break;
            case Screen.Pause:
                if (_input.Pause || _input.Confirm) _screen = Screen.Play;
                if (_input.Cancel) { _runtime = null; _screen = Screen.Campaign; }
                if (_input.Typed == 'n') { StartMission(_selectedMission, false); }
                break;
            case Screen.Debrief:
                if (_input.Confirm || _input.Cancel) _screen = Screen.Campaign;
                if (_input.Typed == 'u') _screen = Screen.Upgrades;
                break;
            case Screen.Upgrades:
                UpdateUpgrades();
                break;
        }
    }

    private void UpdateCampaign()
    {
        var nodes = _campaignDef.Nodes;
        if (nodes.Length == 0) return;
        if (_input.MenuRight || _input.MenuDown) _campaignIndex = (_campaignIndex + 1) % nodes.Length;
        if (_input.MenuLeft || _input.MenuUp) _campaignIndex = (_campaignIndex - 1 + nodes.Length) % nodes.Length;
        _selectedMission = nodes[_campaignIndex].Id;
        if (_input.Typed == 'u') { _screen = Screen.Upgrades; _menuIndex = 0; }
        if (_input.Cancel) _screen = Screen.Title;
        if (_input.Confirm)
        {
            if (_campaign.IsUnlocked(_selectedMission))
                _screen = Screen.Briefing;
            else
                Toast("Mission locked.");
        }
    }

    private void UpdateUpgrades()
    {
        var ups = _campaignDef.Upgrades;
        if (ups.Length == 0) { _screen = Screen.Campaign; return; }
        if (_input.MenuDown) _menuIndex = (_menuIndex + 1) % ups.Length;
        if (_input.MenuUp) _menuIndex = (_menuIndex - 1 + ups.Length) % ups.Length;
        if (_input.Confirm)
        {
            if (_campaign.TryBuyUpgrade(ups[_menuIndex].Id, out var err))
            {
                SaveSystem.Save(_campaign, _savePath);
                Toast("Upgrade installed.");
            }
            else Toast(err);
        }
        if (_input.Cancel) _screen = Screen.Campaign;
    }

    private void StartMission(string id, bool headless)
    {
        if (!_missions.TryGetValue(id, out var def))
        {
            Toast("Missing mission data.");
            return;
        }
        _selectedMission = id;
        _runtime = new MissionRuntime(def, Loadout.FromCampaign(_campaign));
        _camSmooth = Vec3.Zero;
        if (!headless) _screen = Screen.Play;
    }

    private void Draw()
    {
        if (_screen is Screen.Play or Screen.Pause or Screen.Debrief && _runtime != null)
        {
            var p = _runtime.Player;
            _camera.FromHelicopter(p.Position, p.Yaw, p.Velocity, p.Bank, _fb.Height);
            float ground = _runtime.StaticWorld.GroundHeightAt(p.Position.X, p.Position.Z);
            _camera.Height = Math.Max(_camera.Height, ground + 14f);
            _space.Render(_runtime.StaticWorld, _camera, _fb, _time);
            BillboardRenderer.DrawMission(_space, _camera, _fb, _runtime.StaticWorld, _runtime);
            _fb.FinishScene();
            CockpitOverlay.Draw(_fb, _runtime);
            return;
        }

        DrawAttract();
    }

    private void DrawAttract()
    {
        var world = _attract!;
        float hx = 28 + MathF.Cos(_attractYaw) * 16f;
        float hz = 28 + MathF.Sin(_attractYaw) * 16f;
        float hy = world.GroundHeightAt(hx, hz) + 20f;
        _camera.X = hx;
        _camera.Z = hz;
        _camera.Height = hy;
        _camera.Yaw = _attractYaw + MathF.PI * 0.5f;
        _camera.Pitch = -0.12f;
        _camera.Roll = MathF.Sin(_time * 0.35f) * 0.03f;
        _camera.Horizon = _fb.Height * 0.38f + _camera.Pitch * _fb.Height;
        _space.Render(world, _camera, _fb, _time);
        BillboardRenderer.DrawProps(_space, _camera, _fb, world);
        _fb.FinishScene();
    }

    private void OverlayUi()
    {
        var white = new Rgb(240, 240, 230);
        var gold = new Rgb(255, 210, 80);
        var dim = new Rgb(180, 190, 200);
        var red = new Rgb(255, 90, 80);
        var green = new Rgb(90, 220, 120);
        int w = _cells.Width;
        int h = _cells.Height;

        switch (_screen)
        {
            case Screen.Title:
                _cells.PutTextCentered(2, "V O X E L C O P T E R", gold, Rgb.Black);
                _cells.PutTextCentered(4, "terminal helicopter action", dim, Rgb.Black);
                _cells.PutTextCentered(h / 2, "ENTER  campaign", white, Rgb.Black);
                _cells.PutTextCentered(h / 2 + 1, "H      controls", white, Rgb.Black);
                _cells.PutTextCentered(h / 2 + 2, "N      new campaign", white, Rgb.Black);
                _cells.PutTextCentered(h / 2 + 3, "ESC    quit", white, Rgb.Black);
                _cells.PutTextCentered(h - 2, "progress saves automatically", dim, Rgb.Black);
                break;
            case Screen.Help:
                DrawHelp(white, gold, dim);
                break;
            case Screen.Campaign:
                DrawCampaign(white, gold, dim, green);
                break;
            case Screen.Briefing:
                DrawBriefing(white, gold, dim);
                break;
            case Screen.Play:
                DrawHud(white, gold, dim, red, green);
                break;
            case Screen.Pause:
                DrawHud(white, gold, dim, red, green);
                _cells.Dim();
                _cells.PutTextCentered(h / 2 - 1, "PAUSED", gold, Rgb.Black);
                _cells.PutTextCentered(h / 2 + 1, "ENTER resume    N restart    ESC map", white, Rgb.Black);
                break;
            case Screen.Debrief:
                DrawHud(white, gold, dim, red, green);
                _cells.Dim();
                if (_runtime != null)
                {
                    _cells.PutTextCentered(h / 2 - 2, _lastSuccess ? "MISSION COMPLETE" : "MISSION FAILED", _lastSuccess ? green : red, Rgb.Black);
                    if (!_lastSuccess) _cells.PutTextCentered(h / 2 - 1, _runtime.FailReason, white, Rgb.Black);
                    _cells.PutTextCentered(h / 2 + 1, $"SCORE {_runtime.Score}    TIME {_runtime.Time:0.0}s", gold, Rgb.Black);
                    _cells.PutTextCentered(h / 2 + 3, "ENTER campaign    U upgrades", white, Rgb.Black);
                }
                break;
            case Screen.Upgrades:
                DrawUpgrades(white, gold, dim, green);
                break;
        }

        if (_toastTime > 0)
            _cells.PutTextCentered(h - 1, _toast, gold, Rgb.Black);
    }

    private void DrawHelp(Rgb white, Rgb gold, Rgb dim)
    {
        _cells.FillRow(0, Rgb.Black);
        _cells.PutTextCentered(1, "CONTROLS", gold, Rgb.Black);
        string[] lines =
        {
            "W / UP             lift off if landed, otherwise fly forward",
            "S / DOWN           fly back",
            "A/D or LEFT/RIGHT  yaw",
            "Q / E              strafe left / right",
            "R / F or PGUP/PGDN collective (climb / descend)",
            "SPACE              guns",
            "X or TAB           rockets",
            "C                  toggle winch (pickups / hostages)",
            "I or F3            toggle input debug overlay",
            "Land on crates or hostages, or hover with winch down",
            "Land on the base pad to refuel, rearm, repair, drop hostages",
            "P or ESC           pause",
            "H                  this help",
            "Campaign: arrows select, ENTER briefing, U upgrades",
            "ENTER / ESC        confirm / back",
            "Windows uses GetAsyncKeyState so held keys work in Windows Terminal"
        };
        for (int i = 0; i < lines.Length; i++)
            _cells.PutText(3, 3 + i, lines[i], white, Rgb.Black);
        _cells.PutTextCentered(_cells.Height - 2, "ENTER or ESC to return", dim, Rgb.Black);
    }

    private void DrawCampaign(Rgb white, Rgb gold, Rgb dim, Rgb green)
    {
        _cells.PutText(2, 0, "CAMPAIGN MAP", gold, Rgb.Black);
        _cells.PutText(_cells.Width - 22, 0, $"CREDITS {_campaign.Credits}", gold, Rgb.Black);
        var nodes = _campaignDef.Nodes;
        for (int i = 0; i < nodes.Length; i++)
        {
            var n = nodes[i];
            int x = Math.Clamp(n.X, 2, _cells.Width - 18);
            int y = Math.Clamp(n.Y, 2, _cells.Height - 4);
            bool unlocked = _campaign.IsUnlocked(n.Id);
            foreach (var next in n.Unlocks)
            {
                var other = nodes.FirstOrDefault(o => o.Id == next);
                if (other == null) continue;
                int x2 = Math.Clamp(other.X, 2, _cells.Width - 4);
                int y2 = Math.Clamp(other.Y, 2, _cells.Height - 4);
                DrawLink(x + 1, y, x2, y2, unlocked && _campaign.IsUnlocked(next) ? green : dim);
            }
        }

        for (int i = 0; i < nodes.Length; i++)
        {
            var n = nodes[i];
            int x = Math.Clamp(n.X, 2, _cells.Width - 18);
            int y = Math.Clamp(n.Y, 2, _cells.Height - 4);
            bool unlocked = _campaign.IsUnlocked(n.Id);
            bool done = _campaign.IsCompleted(n.Id);
            bool sel = i == _campaignIndex;
            string name = _missions.TryGetValue(n.Id, out var m) ? m.Name : n.Id;
            var color = !unlocked ? dim : done ? green : white;
            if (sel) color = gold;
            string mark = done ? "[*]" : unlocked ? "[ ]" : "[x]";
            _cells.PutText(x, y, $"{mark} {name}", color, Rgb.Black);
        }

        _cells.PutText(2, _cells.Height - 2, "ARROWS select   ENTER fly   U upgrades   ESC title", dim, Rgb.Black);
        if (_missions.TryGetValue(_selectedMission, out var selM))
        {
            string state = !_campaign.IsUnlocked(selM.Id) ? "LOCKED" : _campaign.IsCompleted(selM.Id) ? "COMPLETE" : "READY";
            _cells.PutText(2, _cells.Height - 1, $"{selM.Name}  —  {state}", white, Rgb.Black);
        }
    }

    private void DrawLink(int x0, int y0, int x1, int y1, Rgb color)
    {
        int steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
        if (steps <= 1) return;
        for (int i = 1; i < steps; i++)
        {
            int x = x0 + (x1 - x0) * i / steps;
            int y = y0 + (y1 - y0) * i / steps;
            if ((uint)x >= (uint)_cells.Width || (uint)y >= (uint)_cells.Height) continue;
            ref var cell = ref _cells[x, y];
            if (cell.Glyph == '▀')
            {
                cell.Glyph = Math.Abs(x1 - x0) > Math.Abs(y1 - y0) ? '-' : '|';
                cell.Fg = color;
            }
        }
    }

    private void DrawBriefing(Rgb white, Rgb gold, Rgb dim)
    {
        if (!_missions.TryGetValue(_selectedMission, out var m)) return;
        _cells.PutTextCentered(1, m.Name.ToUpperInvariant(), gold, Rgb.Black);
        Wrap(m.Briefing, 3, 3, _cells.Width - 6, white);
        int y = 10;
        _cells.PutText(3, y++, "OBJECTIVES", gold, Rgb.Black);
        foreach (var obj in m.Objectives)
        {
            string label = string.IsNullOrWhiteSpace(obj.Label) ? obj.Type : obj.Label!;
            _cells.PutText(5, y++, $"- {label}", white, Rgb.Black);
        }
        _cells.PutText(3, y + 1, $"REWARD {m.Reward} credits", dim, Rgb.Black);
        _cells.PutTextCentered(_cells.Height - 2, "ENTER launch    ESC back", dim, Rgb.Black);
    }

    private void DrawHud(Rgb white, Rgb gold, Rgb dim, Rgb red, Rgb green)
    {
        if (_runtime == null) return;
        var p = _runtime.Player;
        float agl = p.Position.Y - _runtime.StaticWorld.GroundHeightAt(p.Position.X, p.Position.Z);
        _cells.PutText(2, 1, $"ALT {p.Position.Y,5:0.0}  AGL {agl,4:0.0}  SPD {p.Speed,4:0.0}  HDG {p.HeadingDegrees,3:0}", white, Rgb.Black);
        _cells.PutText(2, 2, $"GUN {p.GunAmmo,3}  RKT {p.Rockets,2}  {(p.Landed ? "LANDED  W/R LIFT" : p.WinchDown ? "WINCH" : "FLY")}  HST {p.HostagesAboard}", dim, Rgb.Black);
        _cells.PutText(2, _cells.Height - 3, _runtime.StatusLine, gold, Rgb.Black);
        _cells.PutText(2, _cells.Height - 2, $"SCORE {_runtime.Score}   T {_runtime.Time:0}s   H help  P pause  I input", dim, Rgb.Black);
        if (_showInputDebug)
            _cells.PutText(2, _cells.Height - 4, $"IN[{_keys.Name}] {_keys.DebugHeld()}  FWD={_input.Forward} YAW={(_input.YawLeft ? "L" : _input.YawRight ? "R" : "-")} COL={(_input.CollectiveUp ? "+" : _input.CollectiveDown ? "-" : "0")}", green, Rgb.Black);
        if (!p.Alive) _cells.PutTextCentered(_cells.Height / 2, "MAYDAY", red, Rgb.Black);
        if (p.Landed) _cells.PutTextCentered(_cells.Height / 2 + 2, "HOLD W OR R TO LIFT", gold, Rgb.Black);
    }

    private void DrawRadar()
    {
        if (_runtime == null) return;
        int rw = 15, rh = 7;
        int ox = _cells.Width - rw - 1;
        int oy = 0;
        for (int y = 0; y < rh; y++)
        for (int x = 0; x < rw; x++)
        {
            ref var cell = ref _cells[ox + x, oy + y];
            cell.Glyph = (x == 0 || y == 0 || x == rw - 1 || y == rh - 1) ? '+' : ' ';
            cell.Fg = new Rgb(80, 120, 90);
            cell.Bg = new Rgb(8, 16, 10);
        }
        void Blip(Vec3 pos, char ch, Rgb col)
        {
            float dx = pos.X - _runtime.Player.Position.X;
            float dz = pos.Z - _runtime.Player.Position.Z;
            float c = MathF.Cos(-_runtime.Player.Yaw);
            float s = MathF.Sin(-_runtime.Player.Yaw);
            float rx = dx * c - dz * s;
            float rz = dx * s + dz * c;
            int px = ox + rw / 2 + (int)(rx / 4f);
            int py = oy + rh / 2 - (int)(rz / 4f);
            if (px <= ox || py <= oy || px >= ox + rw - 1 || py >= oy + rh - 1) return;
            ref var cell = ref _cells[px, py];
            cell.Glyph = ch;
            cell.Fg = col;
        }
        foreach (var e in _runtime.Enemies)
            if (e.Alive) Blip(e.Position, 'e', new Rgb(255, 70, 70));
        foreach (var h in _runtime.Hostages)
            if (!h.Rescued) Blip(h.Position, 'h', new Rgb(255, 220, 120));
        foreach (var t in _runtime.Convoy)
            if (t.Alive) Blip(t.Position, 'c', new Rgb(80, 160, 255));
        ref var me = ref _cells[ox + rw / 2, oy + rh / 2];
        me.Glyph = 'A';
        me.Fg = new Rgb(120, 255, 140);
    }

    private void DrawUpgrades(Rgb white, Rgb gold, Rgb dim, Rgb green)
    {
        _cells.PutTextCentered(1, "FIELD UPGRADES", gold, Rgb.Black);
        _cells.PutTextCentered(2, $"CREDITS {_campaign.Credits}", white, Rgb.Black);
        var ups = _campaignDef.Upgrades;
        for (int i = 0; i < ups.Length; i++)
        {
            var u = ups[i];
            int lvl = _campaign.UpgradeLevel(u.Id);
            int cost = lvl < u.MaxLevel && lvl < u.Costs.Length ? u.Costs[lvl] : 0;
            string line = $"{(i == _menuIndex ? ">" : " ")} {u.Name}  lv {lvl}/{u.MaxLevel}  {(lvl >= u.MaxLevel ? "MAX" : cost + " cr")}";
            _cells.PutText(4, 5 + i * 2, line, i == _menuIndex ? gold : white, Rgb.Black);
            _cells.PutText(6, 6 + i * 2, u.Description, dim, Rgb.Black);
        }
        _cells.PutTextCentered(_cells.Height - 2, "ENTER buy    ESC back", dim, Rgb.Black);
    }

    private void Wrap(string text, int x, int y, int width, Rgb color)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var line = "";
        int cy = y;
        foreach (var w in words)
        {
            if (line.Length + w.Length + 1 > width)
            {
                _cells.PutText(x, cy++, line, color, Rgb.Black);
                line = w;
            }
            else line = line.Length == 0 ? w : line + " " + w;
        }
        if (line.Length > 0) _cells.PutText(x, cy, line, color, Rgb.Black);
    }

    private static string Bar(float v, float max)
    {
        int n = 8;
        int fill = (int)Math.Clamp(v / Math.Max(1, max) * n, 0, n);
        return "[" + new string('#', fill) + new string('-', n - fill) + "]";
    }

    private int FirstUnlockedIndex()
    {
        for (int i = 0; i < _campaignDef.Nodes.Length; i++)
            if (_campaign.IsUnlocked(_campaignDef.Nodes[i].Id)) return i;
        return 0;
    }

    private void Toast(string msg)
    {
        _toast = msg;
        _toastTime = 2.2f;
    }
}
