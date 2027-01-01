using VoxelCopter.Entities;
using VoxelCopter.Missions;

namespace VoxelCopter.Rendering;

public static class CockpitOverlay
{
    public static void Draw(FrameBuffer fb, MissionRuntime runtime)
    {
        int w = fb.Width, h = fb.Height;
        var frame = new Rgb(28, 32, 30);
        var frameHi = new Rgb(52, 58, 54);
        var glass = new Rgb(18, 28, 24);
        var hud = new Rgb(90, 255, 140);
        var warn = new Rgb(255, 190, 70);

        // Canopy struts
        int strut = Math.Max(2, w / 70);
        fb.FillRect(0, 0, strut + 1, h, frame);
        fb.FillRect(w - strut - 1, 0, strut + 1, h, frame);
        fb.FillRect(0, 0, w, Math.Max(2, h / 28), frame);
        // Diagonal canopy bows
        DrawLine(fb, strut, h / 8, w / 5, 0, frameHi);
        DrawLine(fb, w - strut, h / 8, w - w / 5, 0, frameHi);
        DrawLine(fb, w / 2, 0, w / 2, h / 10, frame);

        // Instrument panel
        int panelTop = h - Math.Max(10, h / 6);
        fb.FillRect(0, panelTop, w, h - panelTop, new Rgb(22, 24, 22));
        fb.FillRect(0, panelTop, w, 1, frameHi);

        var p = runtime.Player;
        DrawGauge(fb, 4, panelTop + 2, 18, 6, p.Fuel / p.Loadout.MaxFuel, new Rgb(60, 180, 80), "FUEL");
        DrawGauge(fb, 26, panelTop + 2, 18, 6, p.Armor / p.Loadout.MaxArmor, new Rgb(70, 140, 220), "ARM");
        DrawGauge(fb, w - 44, panelTop + 2, 18, 6, p.Collective, warn, "COL");

        // Reticle
        int cx = w / 2, cy = (int)(h * 0.42f);
        var ret = p.Landed ? warn : hud;
        DrawLine(fb, cx - 6, cy, cx - 2, cy, ret);
        DrawLine(fb, cx + 2, cy, cx + 6, cy, ret);
        DrawLine(fb, cx, cy - 6, cx, cy - 2, ret);
        DrawLine(fb, cx, cy + 2, cx, cy + 6, ret);
        fb.Set(cx, cy, ret);

        // Heading tape
        DrawCompass(fb, p.Yaw, hud);

        // Radar
        DrawRadar(fb, runtime, panelTop);
    }

    private static void DrawGauge(FrameBuffer fb, int x, int y, int w, int h, float t, Rgb fill, string _)
    {
        fb.FillRect(x, y, w, h, new Rgb(8, 10, 8));
        int fw = (int)(Math.Clamp(t, 0, 1) * (w - 2));
        fb.FillRect(x + 1, y + 1, fw, h - 2, fill);
    }

    private static void DrawCompass(FrameBuffer fb, float yaw, Rgb hud)
    {
        int w = fb.Width;
        int y = Math.Max(3, fb.Height / 22);
        int cx = w / 2;
        fb.FillRect(cx - 28, y, 56, 5, new Rgb(10, 16, 12));
        float deg = yaw * 180f / MathF.PI;
        for (int d = -60; d <= 60; d += 15)
        {
            float a = deg + d;
            int x = cx + d / 2;
            if (x < cx - 26 || x > cx + 26) continue;
            int tick = ((int)MathF.Round(a) % 90 == 0) ? 4 : 2;
            fb.FillRect(x, y + 5 - tick, 1, tick, hud);
        }
        fb.FillRect(cx, y, 1, 5, new Rgb(255, 220, 80));
    }

    private static void DrawRadar(FrameBuffer fb, MissionRuntime runtime, int panelTop)
    {
        int rw = 22, rh = 16;
        int ox = fb.Width - rw - 4;
        int oy = panelTop + 2;
        fb.FillRect(ox, oy, rw, rh, new Rgb(6, 14, 10));
        var edge = new Rgb(40, 90, 60);
        fb.FillRect(ox, oy, rw, 1, edge);
        fb.FillRect(ox, oy + rh - 1, rw, 1, edge);
        fb.FillRect(ox, oy, 1, rh, edge);
        fb.FillRect(ox + rw - 1, oy, 1, rh, edge);

        void Blip(Vec3 pos, Rgb col)
        {
            float dx = pos.X - runtime.Player.Position.X;
            float dz = pos.Z - runtime.Player.Position.Z;
            float c = MathF.Cos(-runtime.Player.Yaw);
            float s = MathF.Sin(-runtime.Player.Yaw);
            float rx = dx * c - dz * s;
            float rz = dx * s + dz * c;
            int px = ox + rw / 2 + (int)(rx / 3.2f);
            int py = oy + rh / 2 - (int)(rz / 3.2f);
            if (px <= ox || py <= oy || px >= ox + rw - 1 || py >= oy + rh - 1) return;
            fb.Set(px, py, col);
        }

        foreach (var e in runtime.Enemies)
            if (e.Alive) Blip(e.Position, new Rgb(255, 70, 70));
        foreach (var h in runtime.Hostages)
            if (!h.Rescued) Blip(h.Position, new Rgb(255, 220, 120));
        foreach (var t in runtime.Convoy)
            if (t.Alive) Blip(t.Position, new Rgb(80, 160, 255));
        fb.Set(ox + rw / 2, oy + rh / 2, new Rgb(120, 255, 140));
    }

    private static void DrawLine(FrameBuffer fb, int x0, int y0, int x1, int y1, Rgb color)
    {
        int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
        int dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
        int err = dx + dy;
        while (true)
        {
            fb.Set(x0, y0, color);
            if (x0 == x1 && y0 == y1) break;
            int e2 = 2 * err;
            if (e2 >= dy) { err += dy; x0 += sx; }
            if (e2 <= dx) { err += dx; y0 += sy; }
        }
    }
}
