using VoxelCopter.Entities;
using VoxelCopter.Missions;
using VoxelCopter.World;

namespace VoxelCopter.Rendering;

public static class BillboardRenderer
{
    public static void DrawWorld(VoxelSpaceRenderer space, VoxelSpaceCamera cam, FrameBuffer fb, HeightmapTerrain terrain, MissionRuntime? runtime)
    {
        foreach (var prop in terrain.Props)
            DrawProp(space, cam, fb, prop);

        if (runtime == null) return;

        foreach (var e in runtime.Enemies)
        {
            if (!e.Alive) continue;
            var color = e.Kind switch
            {
                EnemyKind.Tank => new Rgb(86, 96, 52),
                EnemyKind.Chopper => new Rgb(150, 52, 46),
                _ => new Rgb(110, 108, 78)
            };
            float h = e.Kind == EnemyKind.Chopper ? 3.2f : 2.4f;
            DrawSprite(space, cam, fb, e.Position.WithY(terrain.GroundHeightAt(e.Position.X, e.Position.Z)), h, 2.2f, color, e.Kind == EnemyKind.Chopper);
        }

        foreach (var t in runtime.Convoy)
        {
            if (!t.Alive) continue;
            DrawSprite(space, cam, fb, t.Position, 2.2f, 2.4f, new Rgb(60, 90, 150), false);
        }

        foreach (var h in runtime.Hostages)
        {
            if (h.Rescued) continue;
            DrawSprite(space, cam, fb, h.Position, 2.4f, 1.1f, new Rgb(230, 200, 150), false);
        }

        foreach (var p in runtime.Pickups)
        {
            if (p.Taken) continue;
            var c = p.Type switch
            {
                "ammo" => new Rgb(220, 190, 50),
                "armor" => new Rgb(70, 140, 220),
                _ => new Rgb(50, 190, 80)
            };
            DrawSprite(space, cam, fb, p.Position, 1.6f, 1.2f, c, false);
        }

        foreach (var b in runtime.Beacons)
            DrawSprite(space, cam, fb, b, 10f, 1.1f, new Rgb(70, 220, 255), false);

        foreach (var pr in runtime.Projectiles)
        {
            var c = pr.Explosive ? new Rgb(255, 120, 40) : new Rgb(255, 230, 90);
            DrawSprite(space, cam, fb, pr.Position, 0.7f, 0.5f, c, false);
        }

        foreach (var ex in runtime.Explosions)
            DrawSprite(space, cam, fb, ex.Position, 3.5f, 3.5f, new Rgb(255, 160, 40), false);
    }

    private static void DrawProp(VoxelSpaceRenderer space, VoxelSpaceCamera cam, FrameBuffer fb, WorldProp prop)
    {
        var ground = new Vec3(prop.X, 0, prop.Z);
        // Height filled by caller via terrain sample inside DrawSprite overload.
        DrawSpriteAt(space, cam, fb, prop.X, prop.Z, prop.Height, prop.Width, prop.Color, prop.Kind == PropKind.Tree);
    }

    private static void DrawSprite(VoxelSpaceRenderer space, VoxelSpaceCamera cam, FrameBuffer fb, Vec3 pos, float height, float width, Rgb color, bool tree)
    {
        DrawSpriteAt(space, cam, fb, pos.X, pos.Z, height, width, color, tree, pos.Y);
    }

    private static void DrawSpriteAt(VoxelSpaceRenderer space, VoxelSpaceCamera cam, FrameBuffer fb, float x, float z, float height, float width, Rgb color, bool tree, float? absY = null)
    {
        float baseY = absY ?? 0;
        // If absY not given, treat as sitting on terrain: recover from camera projection using height only.
        var basePos = new Vec3(x, absY ?? (cam.Height - 8f), z);
        if (absY == null)
        {
            // Place base using a synthetic height: project both base and top from camera height difference.
            // We pass world Y as 0 and add terrain later by sampling via projection of two points.
        }

        // Project a point at the object's base. If absY is null, estimate from camera: use Ground via heightmap not available here.
        // Callers that know Y pass it; props sit on terrain so we encode base as cam-relative later.
        if (absY == null)
            basePos = new Vec3(x, 0, z);

        if (!space.Project(cam, fb, new Vec3(x, absY ?? 0, z), out int sx, out int syBase, out float depth, out float size))
            return;

        // If base Y was 0, reproject using a guessed ground: keep syBase and lift by height.
        float topY = (absY ?? 0) + height;
        if (absY == null)
        {
            // Props: base is terrain. Approximate by projecting with Y = 0 then shifting using camera.
            // Better: store ground in prop draw by sampling outside. We'll pass terrain heights from DrawWorld overload.
        }

        if (!space.Project(cam, fb, new Vec3(x, topY, z), out _, out int syTop, out _, out _))
            return;

        if (sx < 0 || sx >= fb.Width) return;
        if (depth > space.ColumnDepth[Math.Clamp(sx, 0, fb.Width - 1)] + 1.5f && syBase > space.YBuffer[Math.Clamp(sx, 0, fb.Width - 1)])
            return;
        if (tree && depth < 4.5f) return;

        int halfW = Math.Max(1, (int)(width * size * (tree ? 0.32f : 0.5f)));
        int y0 = Math.Min(syTop, syBase);
        int y1 = Math.Max(syTop, syBase);
        if (tree)
        {
            // Trunk
            fb.FillRect(sx, y0 + (y1 - y0) / 2, 1, Math.Max(1, (y1 - y0) / 2), new Rgb(92, 62, 36));
            int canopy = Math.Max(2, halfW);
            fb.FillRect(sx - canopy, y0, canopy * 2, Math.Max(2, (y1 - y0) / 2 + 1), color);
        }
        else
        {
            fb.FillRect(sx - halfW, y0, halfW * 2, Math.Max(2, y1 - y0), color);
            if (y1 - y0 > 4)
                fb.FillRect(sx - halfW + 1, y0 + 1, Math.Max(1, halfW), 1, color.Scale(1.2f));
        }
    }

    private static void DrawGlow(VoxelSpaceRenderer space, VoxelSpaceCamera cam, FrameBuffer fb, float x, float z, float height, float width, Rgb color, float absY)
    {
        if (!space.Project(cam, fb, new Vec3(x, absY, z), out int sx, out int syBase, out float depth, out float size))
            return;
        if (!space.Project(cam, fb, new Vec3(x, absY + height, z), out _, out int syTop, out _, out _))
            return;
        if (sx < 0 || sx >= fb.Width) return;
        if (depth > space.ColumnDepth[Math.Clamp(sx, 0, fb.Width - 1)] + 1.5f && syBase > space.YBuffer[Math.Clamp(sx, 0, fb.Width - 1)])
            return;

        int halfW = Math.Max(1, (int)(width * size * 0.5f));
        int y0 = Math.Min(syTop, syBase);
        int y1 = Math.Max(syTop, syBase);
        fb.FillRectAdd(sx - halfW, y0, halfW * 2, Math.Max(2, y1 - y0), color);
    }

    public static void DrawProps(VoxelSpaceRenderer space, VoxelSpaceCamera cam, FrameBuffer fb, HeightmapTerrain terrain)
    {
        foreach (var prop in terrain.Props)
        {
            if (prop.Kind == PropKind.Tree) continue;
            float ground = terrain.GroundHeightAt(prop.X, prop.Z);
            float w = Math.Max(2.4f, prop.Width * 0.5f);
            DrawSpriteAt(space, cam, fb, prop.X, prop.Z, prop.Height, w, prop.Color, false, ground);
        }
    }

    public static void DrawMission(VoxelSpaceRenderer space, VoxelSpaceCamera cam, FrameBuffer fb, HeightmapTerrain terrain, MissionRuntime runtime)
    {
        DrawProps(space, cam, fb, terrain);

        foreach (var e in runtime.Enemies)
        {
            if (!e.Alive) continue;
            var color = e.Kind switch
            {
                EnemyKind.Tank => new Rgb(86, 96, 52),
                EnemyKind.Chopper => new Rgb(168, 58, 50),
                _ => new Rgb(120, 116, 82)
            };
            float ground = e.Kind == EnemyKind.Chopper ? e.Position.Y : terrain.GroundHeightAt(e.Position.X, e.Position.Z);
            float h = e.Kind == EnemyKind.Chopper ? 2.8f : 2.2f;
            DrawSpriteAt(space, cam, fb, e.Position.X, e.Position.Z, h, 2.3f, color, false, ground);
        }

        foreach (var t in runtime.Convoy)
        {
            if (!t.Alive) continue;
            DrawSpriteAt(space, cam, fb, t.Position.X, t.Position.Z, 2.1f, 2.4f, new Rgb(64, 96, 156), false, terrain.GroundHeightAt(t.Position.X, t.Position.Z));
        }

        foreach (var h in runtime.Hostages)
        {
            if (h.Rescued) continue;
            DrawSpriteAt(space, cam, fb, h.Position.X, h.Position.Z, 2.3f, 1.0f, new Rgb(232, 204, 156), false, terrain.GroundHeightAt(h.Position.X, h.Position.Z));
        }

        foreach (var p in runtime.Pickups)
        {
            if (p.Taken) continue;
            var c = p.Type switch
            {
                "ammo" => new Rgb(220, 190, 50),
                "armor" => new Rgb(70, 140, 220),
                _ => new Rgb(50, 190, 80)
            };
            DrawSpriteAt(space, cam, fb, p.Position.X, p.Position.Z, 1.5f, 1.2f, c, false, terrain.GroundHeightAt(p.Position.X, p.Position.Z));
        }

        foreach (var b in runtime.Beacons)
            DrawGlow(space, cam, fb, b.X, b.Z, 12f, 1.0f, new Rgb(18, 70, 90), terrain.GroundHeightAt(b.X, b.Z));

        foreach (var pr in runtime.Projectiles)
        {
            var c = pr.Explosive ? new Rgb(90, 36, 8) : new Rgb(80, 70, 18);
            DrawGlow(space, cam, fb, pr.Position.X, pr.Position.Z, 0.6f, 0.45f, c, pr.Position.Y);
        }

        foreach (var ex in runtime.Explosions)
            DrawGlow(space, cam, fb, ex.Position.X, ex.Position.Z, 3.2f, 3.2f, new Rgb(110, 52, 10), ex.Position.Y);
    }
}
