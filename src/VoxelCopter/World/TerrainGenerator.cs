using VoxelCopter.Missions;
using VoxelCopter.Rendering;

namespace VoxelCopter.World;

public static class TerrainGenerator
{
    public static HeightmapTerrain Generate(WorldDef def)
    {
        int sx = Math.Clamp(def.SizeX, 32, 160);
        int sz = Math.Clamp(def.SizeZ, 32, 160);
        var terrain = new HeightmapTerrain(sx, sz, mapScale: 3);
        int seed = def.Seed;
        float sea = Math.Clamp(def.SeaLevel, 2, 12);
        terrain.SeaLevel = sea;
        string biome = def.Biome ?? "temperate";

        float relief = biome switch
        {
            "desert" => 16f,
            "coastal" => 22f,
            "alpine" => 38f,
            "urban" => 12f,
            _ => 26f
        };

        int mw = terrain.MapW;
        int mh = terrain.MapH;
        var raw = new float[mw * mh];

        for (int mz = 0; mz < mh; mz++)
        for (int mx = 0; mx < mw; mx++)
        {
            float nx = mx / (float)mw;
            float nz = mz / (float)mh;
            float n = Noise.Fbm(nx * 3.4f, nz * 3.4f, seed, 6);
            float ridge = 1f - MathF.Abs(Noise.Fbm(nx * 2.2f + 11f, nz * 2.2f, seed + 17, 4) * 2f - 1f);
            float detail = Noise.Fbm(nx * 9f, nz * 9f, seed + 41, 3);
            float edge = EdgeFalloff(mx, mz, mw, mh);
            float h = sea + 2f + n * relief + ridge * ridge * (biome == "alpine" ? 14f : 6f) + detail * 2.2f;
            if (biome == "coastal")
                h -= (1f - nz) * 8f;
            if (biome == "desert")
                h = sea + 1.5f + n * relief * 0.7f + ridge * 4f;
            h *= 0.42f + 0.58f * edge;
            raw[mz * mw + mx] = h;
        }

        ThermalErode(raw, mw, mh, iterations: 8);
        CarveRivers(raw, mw, mh, sea, seed);
        Smooth(raw, mw, mh, passes: 2);

        for (int mz = 0; mz < mh; mz++)
        for (int mx = 0; mx < mw; mx++)
        {
            float h = raw[mz * mw + mx];
            float slope = Slope(raw, mw, mh, mx, mz);
            var color = ColorFor(biome, h, sea, slope, mx, mz, seed);
            if (h < sea)
            {
                h = sea - 0.15f;
                color = WaterColor(mx, mz, seed);
            }
            terrain.SetMap(mx, mz, h, color);
        }

        if (def.Trees)
            ScatterTrees(terrain, seed, def.TreeDensity, biome);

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

        terrain.RecomputeMaxHeight();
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
            Trees = true,
            TreeDensity = 0.04f,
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
                if (best >= 0 && maxDiff > 1.15f)
                {
                    float move = (maxDiff - 1.15f) * 0.35f;
                    next[i] -= move;
                    next[best] += move;
                }
            }
            Array.Copy(next, h, h.Length);
        }
    }

    private static void CarveRivers(float[] h, int w, int d, float sea, int seed)
    {
        var acc = new float[h.Length];
        for (int i = 0; i < acc.Length; i++) acc[i] = 1f;

        var order = Enumerable.Range(0, h.Length).OrderByDescending(i => h[i]).ToArray();
        int[] ox = { 1, -1, 0, 0, 1, 1, -1, -1 };
        int[] oz = { 0, 0, 1, -1, 1, -1, 1, -1 };
        foreach (int i in order)
        {
            int x = i % w;
            int z = i / w;
            if (x <= 0 || z <= 0 || x >= w - 1 || z >= d - 1) continue;
            int best = i;
            float bestH = h[i];
            for (int k = 0; k < 8; k++)
            {
                int ni = (z + oz[k]) * w + (x + ox[k]);
                if (h[ni] < bestH)
                {
                    bestH = h[ni];
                    best = ni;
                }
            }
            if (best != i) acc[best] += acc[i];
        }

        for (int i = 0; i < h.Length; i++)
        {
            if (acc[i] < 28f) continue;
            float carve = MathF.Min(5.5f, MathF.Log(acc[i]) * 0.85f);
            h[i] -= carve;
            if (h[i] < sea + 0.4f && acc[i] > 50f)
                h[i] = Math.Min(h[i], sea - 0.2f);
        }

        // A couple of authored valley seeds so maps always have readable lowlands.
        for (int n = 0; n < 3; n++)
        {
            int x = 8 + (int)(Noise.Hash(n, 3, seed) * (w - 16));
            int z = 8 + (int)(Noise.Hash(n, 9, seed + 2) * (d - 16));
            for (int s = 0; s < 40; s++)
            {
                if (x <= 1 || z <= 1 || x >= w - 2 || z >= d - 2) break;
                h[z * w + x] -= 1.4f;
                int best = 0;
                float bestH = float.MaxValue;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + ox[k], nz = z + oz[k];
                    float hh = h[nz * w + nx];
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
                float s = 0;
                for (int oz = -1; oz <= 1; oz++)
                for (int ox = -1; ox <= 1; ox++)
                    s += h[(z + oz) * w + (x + ox)];
                tmp[z * w + x] = s / 9f;
            }
            for (int z = 1; z < d - 1; z++)
            for (int x = 1; x < w - 1; x++)
                h[z * w + x] = tmp[z * w + x];
        }
    }

    private static float Slope(float[] h, int w, int d, int x, int z)
    {
        float hx = h[z * w + Math.Clamp(x + 1, 0, w - 1)] - h[z * w + Math.Clamp(x - 1, 0, w - 1)];
        float hz = h[Math.Clamp(z + 1, 0, d - 1) * w + x] - h[Math.Clamp(z - 1, 0, d - 1) * w + x];
        return MathF.Sqrt(hx * hx + hz * hz);
    }

    private static Rgb ColorFor(string biome, float h, float sea, float slope, int x, int z, int seed)
    {
        float n = Noise.Hash(x, z, seed + 5);
        if (h <= sea + 1.1f) return new Rgb(196, 178, 112);
        if (slope > 3.4f || h > sea + 22f)
        {
            if (h > sea + 28f || biome == "alpine" && h > sea + 24f)
                return new Rgb(226, 232, 238);
            return new Rgb((byte)(112 + n * 20), (byte)(112 + n * 16), (byte)(118 + n * 14));
        }
        if (biome == "desert")
            return new Rgb((byte)(186 + n * 20), (byte)(158 + n * 16), (byte)(92 + n * 10));
        if (h > sea + 16f)
            return new Rgb(92, 118, 64);
        byte g = (byte)(78 + n * 50);
        byte r = (byte)(42 + n * 28);
        return new Rgb(r, g, (byte)(36 + n * 18));
    }

    private static Rgb WaterColor(int x, int z, int seed)
    {
        float n = Noise.Hash(x, z, seed + 8);
        return new Rgb((byte)(24 + n * 10), (byte)(72 + n * 20), (byte)(128 + n * 30));
    }

    private static void ScatterTrees(HeightmapTerrain terrain, int seed, float density, string biome)
    {
        if (biome == "desert") return;
        density = Math.Clamp(density <= 0 ? 0.03f : density, 0.008f, 0.09f);
        for (int z = 3; z < terrain.SizeZ - 3; z++)
        for (int x = 3; x < terrain.SizeX - 3; x++)
        {
            if (Noise.Hash(x, z, seed + 77) > density) continue;
            float h = terrain.GroundHeight(x, z);
            if (h <= terrain.SeaLevel + 1.4f) continue;
            if (h > terrain.SeaLevel + 20f) continue;
            terrain.Props.Add(new WorldProp
            {
                Kind = PropKind.Tree,
                X = x + 0.5f,
                Z = z + 0.5f,
                Width = 1.1f + Noise.Hash(x, z, seed) * 0.7f,
                Height = 3.2f + Noise.Hash(x, z, seed + 3) * 2.2f,
                Color = new Rgb(28, (byte)(90 + Noise.Hash(x, z, seed + 4) * 40), 36)
            });
        }
    }

    private static float EdgeFalloff(int x, int z, int sx, int sz)
    {
        float mx = Math.Min(x, sx - 1 - x) / (sx * 0.16f);
        float mz = Math.Min(z, sz - 1 - z) / (sz * 0.16f);
        return Math.Clamp(Math.Min(mx, mz), 0f, 1f);
    }
}
