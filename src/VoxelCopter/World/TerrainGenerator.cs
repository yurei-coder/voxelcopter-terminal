using VoxelCopter.Entities;
using VoxelCopter.Missions;
using VoxelCopter.Rendering;

namespace VoxelCopter.World;

public static class TerrainGenerator
{
    private static readonly Vec3 Sun = new Vec3(0.42f, 0.78f, 0.46f).Normalized();

    public static HeightmapTerrain Generate(WorldDef def)
    {
        int sx = Math.Clamp(def.SizeX, 32, 160);
        int sz = Math.Clamp(def.SizeZ, 32, 160);
        var terrain = new HeightmapTerrain(sx, sz, 1024, 1024);
        int seed = def.Seed;
        float sea = Math.Clamp(def.SeaLevel, 2, 12);
        terrain.SeaLevel = sea;
        string biome = def.Biome ?? "temperate";

        float relief = biome switch
        {
            "desert" => 28f,
            "coastal" => 34f,
            "alpine" => 38f,
            "urban" => 18f,
            _ => 36f
        };

        int mw = terrain.MapW;
        int mh = terrain.MapH;
        var raw = new float[mw * mh];

        for (int mz = 0; mz < mh; mz++)
        for (int mx = 0; mx < mw; mx++)
        {
            float nx = mx / (float)mw;
            float nz = mz / (float)mh;
            // Large landforms only: two low octaves plus a soft ridge.
            float n = Noise.Fbm(nx * 1.35f, nz * 1.35f, seed, 3);
            float broad = Noise.Fbm(nx * 0.7f + 8f, nz * 0.7f, seed + 3, 2);
            float ridge = 1f - MathF.Abs(Noise.Fbm(nx * 1.1f + 4f, nz * 1.1f, seed + 17, 2) * 2f - 1f);
            float edge = EdgeFalloff(mx, mz, mw, mh);
            float h = sea + 1.5f + broad * relief * 0.28f + n * relief * 0.38f + ridge * ridge * (biome == "alpine" ? 10f : 5f);
            if (biome == "coastal")
                h -= MathF.Pow(Math.Clamp((0.42f - nz) / 0.42f, 0f, 1f), 1.2f) * 16f;
            if (biome == "desert")
                h = sea + 1.2f + broad * relief * 0.22f + n * relief * 0.28f + ridge * 3f;
            h = sea + (h - sea) * (0.35f + 0.65f * edge);
            raw[mz * mw + mx] = h;
        }

        Smooth(raw, mw, mh, passes: 5);
        ThermalErode(raw, mw, mh, iterations: 4);
        CarveBroadValleys(raw, mw, mh, sea, seed);
        RaiseMassifs(raw, mw, mh, seed, relief, def.BaseX, def.BaseZ, sx, sz);
        Smooth(raw, mw, mh, passes: 4);
        float ceiling = sea + relief * 1.05f;
        for (int i = 0; i < raw.Length; i++)
            if (raw[i] > ceiling) raw[i] = ceiling;
        if (def.BaseX >= 0 && def.BaseZ >= 0)
            FlattenApron(raw, mw, mh, def.BaseX, def.BaseZ, sx, sz, radius: 9f);

        for (int mz = 0; mz < mh; mz++)
        for (int mx = 0; mx < mw; mx++)
        {
            float h = raw[mz * mw + mx];
            if (h < sea)
                h = sea;
            raw[mz * mw + mx] = h;
        }

        // Flatten water after blur so the shoreline stays calm.
        for (int mz = 0; mz < mh; mz++)
        for (int mx = 0; mx < mw; mx++)
        {
            if (raw[mz * mw + mx] <= sea + 0.35f)
                raw[mz * mw + mx] = sea;
        }

        float peak = sea;
        for (int i = 0; i < raw.Length; i++)
            if (raw[i] > peak) peak = raw[i];

        for (int mz = 0; mz < mh; mz++)
        for (int mx = 0; mx < mw; mx++)
        {
            float h = raw[mz * mw + mx];
            float slope = Slope(raw, mw, mh, mx, mz);
            float light = SunLight(raw, mw, mh, mx, mz);
            var color = ColorFor(biome, h, sea, peak, slope);
            color = color.Scale(light);
            terrain.SetMap(mx, mz, h, color);
        }

        BlurColors(terrain, passes: 2);

        if (def.Buildings != null)
        {
            foreach (var b in def.Buildings)
            {
                float cx = b.X + b.W * 0.5f;
                float cz = b.Z + b.D * 0.5f;
                terrain.Props.Add(new WorldProp
                {
                    Kind = b.Kind == "tower" ? PropKind.Tower : PropKind.Building,
                    X = cx,
                    Z = cz,
                    Width = Math.Max(3, b.W),
                    Depth = Math.Max(3, b.D),
                    Height = Math.Max(4, b.H) * 1.15f,
                    Color = b.Kind switch
                    {
                        "hangar" => new Rgb(150, 156, 162),
                        "bunker" => new Rgb(120, 118, 108),
                        "tower" => new Rgb(156, 86, 72),
                        _ => new Rgb(148, 92, 74)
                    },
                    Label = b.Kind ?? "bldg"
                });
            }
        }

        if (def.BaseX >= 0 && def.BaseZ >= 0)
            terrain.FlattenPad(def.BaseX, def.BaseZ, 5);
        else
        {
            terrain.RecomputeMaxHeight();
            terrain.BuildMips();
        }

        terrain.RecomputeMaxHeight();
        terrain.BuildMips();
        return terrain;
    }

    public static HeightmapTerrain GenerateAttract(int seed = 7)
    {
        return Generate(new WorldDef
        {
            SizeX = 96,
            SizeY = 48,
            SizeZ = 96,
            Seed = seed,
            SeaLevel = 7,
            Biome = "coastal",
            Trees = false,
            TreeDensity = 0f,
            BaseX = 22,
            BaseZ = 22,
            Buildings = new[]
            {
                new BuildingDef { X = 48, Z = 36, W = 7, D = 6, H = 10, Kind = "tower" },
                new BuildingDef { X = 62, Z = 50, W = 8, D = 8, H = 6, Kind = "hangar" }
            }
        });
    }

    private static void ThermalErode(float[] h, int w, int d, int iterations)
    {
        var next = new float[h.Length];
        int[] ox = { 1, -1, 0, 0 };
        int[] oz = { 0, 0, 1, -1 };
        for (int it = 0; it < iterations; it++)
        {
            Array.Copy(h, next, h.Length);
            for (int z = 1; z < d - 1; z++)
            for (int x = 1; x < w - 1; x++)
            {
                int i = z * w + x;
                float here = h[i];
                float maxDiff = 0;
                int best = -1;
                for (int k = 0; k < 4; k++)
                {
                    int ni = (z + oz[k]) * w + (x + ox[k]);
                    float diff = here - h[ni];
                    if (diff > maxDiff)
                    {
                        maxDiff = diff;
                        best = ni;
                    }
                }
                if (best >= 0 && maxDiff > 1.8f)
                {
                    float move = (maxDiff - 1.8f) * 0.22f;
                    next[i] -= move;
                    next[best] += move;
                }
            }
            Array.Copy(next, h, h.Length);
        }
    }

    private static void CarveBroadValleys(float[] h, int w, int d, float sea, int seed)
    {
        // A few long, wide valleys rather than noisy rivulets.
        int[] ox = { 1, -1, 0, 0 };
        int[] oz = { 0, 0, 1, -1 };
        for (int n = 0; n < 4; n++)
        {
            int x = 40 + (int)(Noise.Hash(n, 3, seed) * (w - 80));
            int z = 40 + (int)(Noise.Hash(n, 9, seed + 2) * (d - 80));
            for (int s = 0; s < 220; s++)
            {
                if (x <= 8 || z <= 8 || x >= w - 9 || z >= d - 9) break;
                for (int rz = -7; rz <= 7; rz++)
                for (int rx = -7; rx <= 7; rx++)
                {
                    float dist = MathF.Sqrt(rx * rx + rz * rz);
                    if (dist > 7f) continue;
                    float fall = 1f - dist / 7f;
                    int i = (z + rz) * w + (x + rx);
                    h[i] -= 1.35f * fall;
                    if (h[i] < sea + 0.8f)
                        h[i] = Math.Min(h[i], sea);
                }
                int best = 0;
                float bestH = float.MaxValue;
                for (int k = 0; k < 4; k++)
                {
                    float hh = h[(z + oz[k]) * w + (x + ox[k])];
                    if (hh < bestH) { bestH = hh; best = k; }
                }
                x += ox[best];
                z += oz[best];
            }
        }
    }

    private static void Smooth(float[] h, int w, int d, int passes)
    {
        var tmp = new float[h.Length];
        for (int p = 0; p < passes; p++)
        {
            for (int z = 1; z < d - 1; z++)
            for (int x = 1; x < w - 1; x++)
            {
                float s = h[z * w + x] * 4f;
                s += h[z * w + x - 1] * 2f + h[z * w + x + 1] * 2f;
                s += h[(z - 1) * w + x] * 2f + h[(z + 1) * w + x] * 2f;
                s += h[(z - 1) * w + x - 1] + h[(z - 1) * w + x + 1];
                s += h[(z + 1) * w + x - 1] + h[(z + 1) * w + x + 1];
                tmp[z * w + x] = s / 16f;
            }
            for (int z = 1; z < d - 1; z++)
            for (int x = 1; x < w - 1; x++)
                h[z * w + x] = tmp[z * w + x];
        }
    }

    private static float Slope(float[] h, int w, int d, int x, int z)
    {
        const int span = 8;
        float hx = h[z * w + Math.Clamp(x + span, 0, w - 1)] - h[z * w + Math.Clamp(x - span, 0, w - 1)];
        float hz = h[Math.Clamp(z + span, 0, d - 1) * w + x] - h[Math.Clamp(z - span, 0, d - 1) * w + x];
        return MathF.Sqrt(hx * hx + hz * hz) / (span * 2f);
    }

    private static float SunLight(float[] h, int w, int d, int x, int z)
    {
        const int span = 10;
        float hx = h[z * w + Math.Clamp(x + span, 0, w - 1)] - h[z * w + Math.Clamp(x - span, 0, w - 1)];
        float hz = h[Math.Clamp(z + span, 0, d - 1) * w + x] - h[Math.Clamp(z - span, 0, d - 1) * w + x];
        var n = new Vec3(-hx, span * 0.85f, -hz).Normalized();
        float ndotl = MathF.Max(0f, Vec3.Dot(n, Sun));
        // Soft directional sun, kept continuous so the colour map stays a smooth gradient.
        return 0.38f + 0.62f * ndotl;
    }

    private static Rgb ColorFor(string biome, float h, float sea, float peak, float slope)
    {
        if (h <= sea + 0.05f)
            return new Rgb(34, 88, 138);

        float elev = h - sea;
        float span = Math.Max(8f, peak - sea);
        float t = elev / span;

        // Five-colour biome palette, blended by elevation and slope. No noise dither.
        var sand = biome == "desert" ? new Rgb(206, 176, 104) : new Rgb(194, 178, 118);
        var grass = biome == "desert" ? new Rgb(176, 148, 86) : biome == "alpine" ? new Rgb(72, 124, 68) : new Rgb(78, 140, 64);
        var rock = biome == "desert" ? new Rgb(156, 122, 86) : new Rgb(132, 126, 116);
        var snow = new Rgb(228, 234, 238);

        Rgb c = Rgb.Lerp(sand, grass, SmoothStep(0.35f, 2.4f, elev));
        float rockAmt = Math.Max(SmoothStep(0.12f, 0.28f, slope), SmoothStep(0.58f, 0.80f, t));
        c = Rgb.Lerp(c, rock, rockAmt);
        float snowAt = biome == "alpine" ? 0.78f : 0.90f;
        c = Rgb.Lerp(c, snow, SmoothStep(snowAt, snowAt + 0.12f, t));
        return c;
    }

    private static void BlurColors(HeightmapTerrain terrain, int passes)
    {
        int w = terrain.MapW, h = terrain.MapH;
        var tmp = new Rgb[w * h];
        for (int p = 0; p < passes; p++)
        {
            for (int z = 1; z < h - 1; z++)
            for (int x = 1; x < w - 1; x++)
            {
                int r = 0, g = 0, b = 0, n = 0;
                for (int oz = -1; oz <= 1; oz++)
                for (int ox = -1; ox <= 1; ox++)
                {
                    var c = terrain.Colors[(z + oz) * w + (x + ox)];
                    r += c.R; g += c.G; b += c.B; n++;
                }
                tmp[z * w + x] = new Rgb((byte)(r / n), (byte)(g / n), (byte)(b / n));
            }
            for (int z = 1; z < h - 1; z++)
            for (int x = 1; x < w - 1; x++)
            {
                int i = z * w + x;
                if (terrain.Heights[i] <= terrain.SeaLevel + 0.05f)
                    terrain.Colors[i] = new Rgb(34, 88, 138);
                else
                    terrain.Colors[i] = tmp[i];
            }
        }
    }

    private static void RaiseMassifs(float[] h, int w, int d, int seed, float relief, int baseX, int baseZ, int sizeX, int sizeZ)
    {
        float baseMapX = baseX >= 0 ? baseX / (float)sizeX * w : -9999f;
        float baseMapZ = baseZ >= 0 ? baseZ / (float)sizeZ * d : -9999f;
        float keepOut = Math.Max(w, d) * 0.22f;
        for (int n = 0; n < 5; n++)
        {
            float cx = 80 + Noise.Hash(n, 11, seed) * (w - 160);
            float cz = 80 + Noise.Hash(n, 19, seed + 4) * (d - 160);
            float bdx = cx - baseMapX;
            float bdz = cz - baseMapZ;
            if (bdx * bdx + bdz * bdz < keepOut * keepOut)
            {
                // Push the massif away from the landing pad so the opening view is a valley, not a wall.
                float len = MathF.Max(1f, MathF.Sqrt(bdx * bdx + bdz * bdz));
                cx = Math.Clamp(baseMapX + bdx / len * keepOut, 80, w - 80);
                cz = Math.Clamp(baseMapZ + bdz / len * keepOut, 80, d - 80);
            }
            float radius = 140 + Noise.Hash(n, 23, seed) * 120;
            float peak = relief * (0.32f + Noise.Hash(n, 29, seed) * 0.22f);
            int x0 = Math.Max(1, (int)(cx - radius));
            int x1 = Math.Min(w - 2, (int)(cx + radius));
            int z0 = Math.Max(1, (int)(cz - radius));
            int z1 = Math.Min(d - 2, (int)(cz + radius));
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = (x - cx) / radius;
                float dz = (z - cz) / radius;
                float t = dx * dx + dz * dz;
                if (t >= 1f) continue;
                float fall = 1f - t;
                fall = fall * fall * (3f - 2f * fall);
                h[z * w + x] += peak * fall;
            }
        }
    }

    private static void FlattenApron(float[] h, int mw, int mh, int baseX, int baseZ, int sizeX, int sizeZ, float radius)
    {
        int cx = (int)(baseX / (float)sizeX * mw);
        int cz = (int)(baseZ / (float)sizeZ * mh);
        int r = Math.Max(4, (int)(radius / sizeX * mw));
        cx = Math.Clamp(cx, r + 1, mw - r - 2);
        cz = Math.Clamp(cz, r + 1, mh - r - 2);
        float pad = h[cz * mw + cx];
        for (int z = cz - r; z <= cz + r; z++)
        for (int x = cx - r; x <= cx + r; x++)
        {
            float dx = (x - cx) / (float)r;
            float dz = (z - cz) / (float)r;
            float t = dx * dx + dz * dz;
            if (t > 1f) continue;
            float blend = t < 0.45f ? 1f : 1f - (t - 0.45f) / 0.55f;
            blend = blend * blend * (3f - 2f * blend);
            int i = z * mw + x;
            h[i] = h[i] + (pad - h[i]) * blend;
        }
    }

    private static float SmoothStep(float a, float b, float x)
    {
        float t = Math.Clamp((x - a) / Math.Max(0.0001f, b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static float EdgeFalloff(int x, int z, int sx, int sz)
    {
        float mx = Math.Min(x, sx - 1 - x) / (sx * 0.14f);
        float mz = Math.Min(z, sz - 1 - z) / (sz * 0.14f);
        return Math.Clamp(Math.Min(mx, mz), 0f, 1f);
    }
}
