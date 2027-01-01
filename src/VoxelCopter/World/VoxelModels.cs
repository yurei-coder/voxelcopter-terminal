namespace VoxelCopter.World;

public readonly struct ModelVoxel
{
    public readonly int X, Y, Z;
    public readonly Voxel V;
    public ModelVoxel(int x, int y, int z, Voxel v)
    {
        X = x; Y = y; Z = z; V = v;
    }
}

public static class VoxelModels
{
    public static readonly ModelVoxel[] Helicopter = BuildHelicopter();
    public static readonly ModelVoxel[] EnemyChopper = BuildEnemyChopper();
    public static readonly ModelVoxel[] Tank = BuildTank();
    public static readonly ModelVoxel[] Turret = BuildTurret();
    public static readonly ModelVoxel[] Tree = BuildTree();
    public static readonly ModelVoxel[] Hostage = BuildHostage();
    public static readonly ModelVoxel[] ConvoyTruck = BuildTruck();

    public static void Stamp(VoxelWorld world, IReadOnlyList<ModelVoxel> model, float x, float y, float z, float yaw, Voxel? recolor = null, float scale = 1f)
    {
        float c = MathF.Cos(yaw);
        float s = MathF.Sin(yaw);
        int ox = (int)MathF.Round(x);
        int oy = (int)MathF.Round(y);
        int oz = (int)MathF.Round(z);
        foreach (var m in model)
        {
            int rx = (int)MathF.Round((m.X * c - m.Z * s) * scale);
            int ry = (int)MathF.Round(m.Y * scale);
            int rz = (int)MathF.Round((m.X * s + m.Z * c) * scale);
            world.Set(ox + rx, oy + ry, oz + rz, recolor ?? m.V);
        }
    }

    public static void StampRotor(VoxelWorld world, float x, float y, float z, float yaw, float rotorAngle, Voxel blade, float scale = 1f)
    {
        int ox = (int)MathF.Round(x);
        int oy = (int)MathF.Round(y) + (int)MathF.Round(3 * scale);
        int oz = (int)MathF.Round(z);
        world.Set(ox, oy, oz, Voxel.DarkMetal);
        int reach = Math.Max(4, (int)MathF.Round(6 * scale));
        for (int i = 0; i < 4; i++)
        {
            float a = rotorAngle + i * MathF.PI * 0.5f + yaw;
            float dx = MathF.Cos(a);
            float dz = MathF.Sin(a);
            for (int r = 1; r <= reach; r++)
            {
                int px = ox + (int)MathF.Round(dx * r);
                int pz = oz + (int)MathF.Round(dz * r);
                world.Set(px, oy, pz, blade);
            }
        }
    }

    public static void StampTree(VoxelWorld world, int x, int z, int ground, int seed)
    {
        int trunk = 3 + (seed & 2);
        for (int y = 1; y <= trunk; y++)
            world.Set(x, ground + y, z, Voxel.Wood);
        int top = ground + trunk;
        int radius = 2;
        for (int dy = -1; dy <= 2; dy++)
        for (int dz = -radius; dz <= radius; dz++)
        for (int dx = -radius; dx <= radius; dx++)
        {
            if (dx * dx + dz * dz + dy * dy > radius * radius + 1) continue;
            if (dx == 0 && dz == 0 && dy <= 0) continue;
            var existing = world.Get(x + dx, top + dy, z + dz);
            if (existing == Voxel.Air)
                world.Set(x + dx, top + dy, z + dz, Voxel.Leaves);
        }
    }

    public static void StampBuilding(VoxelWorld world, int x, int z, int w, int d, int h, string kind)
    {
        int ground = 0;
        for (int zz = z; zz < z + d; zz++)
        for (int xx = x; xx < x + w; xx++)
            ground = Math.Max(ground, world.GroundHeight(xx, zz));

        Voxel wall = kind switch
        {
            "bunker" => Voxel.Concrete,
            "hangar" => Voxel.Metal,
            "tower" => Voxel.Brick,
            _ => Voxel.Brick
        };
        Voxel roof = kind == "hangar" ? Voxel.DarkMetal : Voxel.Roof;

        for (int yy = 1; yy <= h; yy++)
        for (int zz = 0; zz < d; zz++)
        for (int xx = 0; xx < w; xx++)
        {
            bool edge = xx == 0 || zz == 0 || xx == w - 1 || zz == d - 1;
            if (!edge && yy < h) continue;
            Voxel v = yy == h ? roof : wall;
            if (yy > 1 && yy < h && edge && ((xx + zz + yy) % 3 == 0) && kind != "bunker")
                v = (yy % 2 == 0) ? Voxel.WindowLit : Voxel.Glass;
            world.Set(x + xx, ground + yy, z + zz, v);
        }
    }

    public static void StampPad(VoxelWorld world, int cx, int cz, int radius = 4)
    {
        int ground = world.GroundHeight(cx, cz);
        for (int z = cz - radius; z <= cz + radius; z++)
        for (int x = cx - radius; x <= cx + radius; x++)
        {
            if ((x - cx) * (x - cx) + (z - cz) * (z - cz) > radius * radius) continue;
            int g = world.GroundHeight(x, z);
            for (int y = Math.Min(g, ground); y <= ground; y++)
                world.Set(x, y, z, y == ground ? Voxel.Pad : Voxel.Concrete);
            for (int y = ground + 1; y < world.SizeY; y++)
            {
                var v = world.Get(x, y, z);
                if (v == Voxel.Leaves || v == Voxel.Wood) world.Set(x, y, z, Voxel.Air);
            }
        }
        world.Set(cx, ground + 1, cz, Voxel.Beacon);
    }

    private static ModelVoxel[] BuildHelicopter()
    {
        var list = new List<ModelVoxel>();
        void Add(int x, int y, int z, Voxel v) => list.Add(new ModelVoxel(x, y, z, v));
        for (int z = -3; z <= 3; z++)
        for (int x = -1; x <= 1; x++)
            Add(x, 1, z, Voxel.HeliBody);
        Add(0, 1, 4, Voxel.HeliBody);
        Add(0, 2, 3, Voxel.HeliGlass);
        Add(-1, 2, 1, Voxel.HeliGlass);
        Add(1, 2, 1, Voxel.HeliGlass);
        Add(0, 2, 1, Voxel.HeliBody);
        Add(0, 2, 0, Voxel.HeliBody);
        for (int z = -6; z <= -4; z++)
            Add(0, 2, z, Voxel.HeliBody);
        Add(0, 3, -6, Voxel.DarkMetal);
        Add(0, 1, -6, Voxel.HeliRotor);
        Add(-2, 0, 1, Voxel.DarkMetal);
        Add(2, 0, 1, Voxel.DarkMetal);
        Add(-2, 0, -1, Voxel.DarkMetal);
        Add(2, 0, -1, Voxel.DarkMetal);
        Add(-1, 0, 2, Voxel.DarkMetal);
        Add(1, 0, 2, Voxel.DarkMetal);
        Add(0, 2, 2, Voxel.HeliGlass);
        return list.ToArray();
    }

    private static ModelVoxel[] BuildEnemyChopper()
    {
        var src = BuildHelicopter();
        var list = new ModelVoxel[src.Length];
        for (int i = 0; i < src.Length; i++)
        {
            var v = src[i].V;
            if (v == Voxel.HeliBody) v = Voxel.EnemyBody;
            if (v == Voxel.HeliGlass) v = Voxel.EnemyAccent;
            list[i] = new ModelVoxel(src[i].X, src[i].Y, src[i].Z, v);
        }
        return list;
    }

    private static ModelVoxel[] BuildTank()
    {
        var list = new List<ModelVoxel>();
        for (int z = -2; z <= 2; z++)
        for (int x = -1; x <= 1; x++)
        {
            list.Add(new ModelVoxel(x, 0, z, Voxel.DarkMetal));
            list.Add(new ModelVoxel(x, 1, z, Voxel.Tank));
        }
        list.Add(new ModelVoxel(0, 2, 0, Voxel.Tank));
        list.Add(new ModelVoxel(0, 2, 1, Voxel.Tank));
        list.Add(new ModelVoxel(0, 2, 2, Voxel.DarkMetal));
        list.Add(new ModelVoxel(0, 2, 3, Voxel.DarkMetal));
        return list.ToArray();
    }

    private static ModelVoxel[] BuildTurret()
    {
        var list = new List<ModelVoxel>
        {
            new(-1, 0, -1, Voxel.Concrete), new(0, 0, -1, Voxel.Concrete), new(1, 0, -1, Voxel.Concrete),
            new(-1, 0, 0, Voxel.Concrete), new(0, 0, 0, Voxel.Concrete), new(1, 0, 0, Voxel.Concrete),
            new(-1, 0, 1, Voxel.Concrete), new(0, 0, 1, Voxel.Concrete), new(1, 0, 1, Voxel.Concrete),
            new(0, 1, 0, Voxel.Turret), new(0, 2, 0, Voxel.Turret),
            new(0, 2, 1, Voxel.DarkMetal), new(0, 2, 2, Voxel.DarkMetal)
        };
        return list.ToArray();
    }

    private static ModelVoxel[] BuildTree()
    {
        return Array.Empty<ModelVoxel>();
    }

    private static ModelVoxel[] BuildHostage()
    {
        return new[]
        {
            new ModelVoxel(0, 0, 0, Voxel.Hostage),
            new ModelVoxel(0, 1, 0, Voxel.Hostage),
            new ModelVoxel(0, 2, 0, Voxel.WindowLit)
        };
    }

    private static ModelVoxel[] BuildTruck()
    {
        var list = new List<ModelVoxel>();
        for (int z = -1; z <= 1; z++)
        for (int x = -1; x <= 1; x++)
            list.Add(new ModelVoxel(x, 0, z, Voxel.Convoy));
        list.Add(new ModelVoxel(0, 1, 1, Voxel.Glass));
        list.Add(new ModelVoxel(0, 1, 0, Voxel.Convoy));
        return list.ToArray();
    }
}
