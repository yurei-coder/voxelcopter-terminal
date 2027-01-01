using VoxelCopter.Missions;

namespace VoxelCopter.World;

public static class TerrainGenerator
{
    public static VoxelWorld Generate(WorldDef def)
    {
        int sx = Math.Clamp(def.SizeX, 32, 160);
        int sy = Math.Clamp(def.SizeY, 16, 64);
        int sz = Math.Clamp(def.SizeZ, 32, 160);
        var world = new VoxelWorld(sx, sy, sz);
        int seed = def.Seed;
        int sea = Math.Clamp(def.SeaLevel, 2, sy / 3);
        world.SeaLevel = sea;
        string biome = def.Biome ?? "temperate";

        float hill = biome switch
        {
            "desert" => 7f,
            "coastal" => 9f,
            "alpine" => 16f,
            "urban" => 6f,
            _ => 11f
        };

        for (int z = 0; z < sz; z++)
        for (int x = 0; x < sx; x++)
        {
            float nx = x / (float)sx;
            float nz = z / (float)sz;
            float n = Noise.Fbm(nx * 4.2f, nz * 4.2f, seed, 5);
            float ridge = MathF.Abs(Noise.Fbm(nx * 2.1f + 20, nz * 2.1f, seed + 9, 3) - 0.5f) * 2f;
            float edge = EdgeFalloff(x, z, sx, sz);
            float h = sea + 1 + n * hill + ridge * (biome == "alpine" ? 6f : 2f);
            if (biome == "coastal")
                h -= (1f - nz) * 5f;
            h *= edge;
            int height = Math.Clamp((int)MathF.Round(h), 1, sy - 8);

            Voxel surface = SurfaceFor(biome, height, sea);
            for (int y = 0; y <= height; y++)
            {
                Voxel v;
                if (y == height) v = surface;
                else if (y >= height - 2) v = surface == Voxel.Sand ? Voxel.Sand : Voxel.Dirt;
                else v = Voxel.Rock;
                world.Set(x, y, z, v);
            }

            if (height < sea)
            {
                for (int y = height + 1; y <= sea; y++)
                    world.Set(x, y, z, Voxel.Water);
                if (height < sea)
                    world.Set(x, height, z, Voxel.Sand);
            }
        }

        world.RecomputeHeightmap();

        if (def.Trees)
            ScatterTrees(world, seed, def.TreeDensity);

        if (def.Buildings != null)
        {
            foreach (var b in def.Buildings)
                VoxelModels.StampBuilding(world, b.X, b.Z, Math.Max(3, b.W), Math.Max(3, b.D), Math.Max(3, b.H), b.Kind ?? "house");
        }

        if (def.BaseX >= 0 && def.BaseZ >= 0)
            VoxelModels.StampPad(world, def.BaseX, def.BaseZ, 5);

        world.RecomputeHeightmap();
        return world;
    }

    public static VoxelWorld GenerateAttract(int seed = 7)
    {
        return Generate(new WorldDef
        {
            SizeX = 72,
            SizeY = 32,
            SizeZ = 72,
            Seed = seed,
            SeaLevel = 6,
            Biome = "coastal",
            Trees = true,
            TreeDensity = 0.035f,
            BaseX = 18,
            BaseZ = 18,
            Buildings = new[]
            {
                new BuildingDef { X = 40, Z = 28, W = 7, D = 6, H = 8, Kind = "tower" },
                new BuildingDef { X = 50, Z = 40, W = 8, D = 8, H = 5, Kind = "hangar" }
            }
        });
    }

    private static Voxel SurfaceFor(string biome, int height, int sea)
    {
        if (height <= sea + 1) return Voxel.Sand;
        return biome switch
        {
            "desert" => height > sea + 8 ? Voxel.Rock : Voxel.Sand,
            "alpine" => height > sea + 12 ? Voxel.Snow : (height > sea + 8 ? Voxel.Rock : Voxel.Grass),
            "urban" => Voxel.Grass,
            "coastal" => height > sea + 10 ? Voxel.Rock : Voxel.Grass,
            _ => height > sea + 11 ? Voxel.Rock : Voxel.Grass
        };
    }

    private static void ScatterTrees(VoxelWorld world, int seed, float density)
    {
        density = Math.Clamp(density <= 0 ? 0.03f : density, 0.005f, 0.08f);
        for (int z = 3; z < world.SizeZ - 3; z++)
        for (int x = 3; x < world.SizeX - 3; x++)
        {
            if (Noise.Hash(x, z, seed + 77) > density) continue;
            int h = 0;
            Voxel top = Voxel.Air;
            for (int y = world.SizeY - 1; y >= 0; y--)
            {
                var v = world.Get(x, y, z);
                if (v != Voxel.Air && v != Voxel.Water)
                {
                    h = y;
                    top = v;
                    break;
                }
            }
            if (top != Voxel.Grass && top != Voxel.Dirt) continue;
            if (h <= world.SeaLevel + 1) continue;
            VoxelModels.StampTree(world, x, z, h, (int)(Noise.Hash(x, z, seed) * 1000));
        }
    }

    private static float EdgeFalloff(int x, int z, int sx, int sz)
    {
        float mx = Math.Min(x, sx - 1 - x) / (sx * 0.18f);
        float mz = Math.Min(z, sz - 1 - z) / (sz * 0.18f);
        float e = Math.Clamp(Math.Min(mx, mz), 0f, 1f);
        return 0.35f + 0.65f * e;
    }
}
