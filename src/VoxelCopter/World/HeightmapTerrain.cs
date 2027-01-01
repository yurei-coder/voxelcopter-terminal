using VoxelCopter.Entities;
using VoxelCopter.Rendering;

namespace VoxelCopter.World;

public enum PropKind
{
    Tree,
    Building,
    Pad,
    Tower
}

public sealed class WorldProp
{
    public PropKind Kind;
    public float X, Z;
    public float Width, Depth, Height;
    public Rgb Color;
    public string Label = "";
}

/// <summary>
/// Continuous heightfield used by gameplay and the Voxel Space renderer.
/// Gameplay coordinates stay in mission units; the map is sampled more densely
/// so the terrain reads as smooth rolling ground rather than cubes.
/// </summary>
public sealed class HeightmapTerrain
{
    public int SizeX { get; }
    public int SizeZ { get; }
    public int MapW { get; }
    public int MapH { get; }
    public int MapScale { get; }
    public float SeaLevel { get; set; }
    public float MaxHeight { get; private set; }
    public float[] Heights { get; }
    public Rgb[] Colors { get; }
    public List<WorldProp> Props { get; } = new();

    public HeightmapTerrain(int sizeX, int sizeZ, int mapScale = 3)
    {
        SizeX = sizeX;
        SizeZ = sizeZ;
        MapScale = Math.Max(1, mapScale);
        MapW = sizeX * MapScale;
        MapH = sizeZ * MapScale;
        Heights = new float[MapW * MapH];
        Colors = new Rgb[MapW * MapH];
    }

    public int Index(int mx, int mz) => mz * MapW + mx;

    public float HeightAtMap(int mx, int mz)
    {
        mx = Math.Clamp(mx, 0, MapW - 1);
        mz = Math.Clamp(mz, 0, MapH - 1);
        return Heights[Index(mx, mz)];
    }

    public Rgb ColorAtMap(int mx, int mz)
    {
        mx = Math.Clamp(mx, 0, MapW - 1);
        mz = Math.Clamp(mz, 0, MapH - 1);
        return Colors[Index(mx, mz)];
    }

    public void SetMap(int mx, int mz, float height, Rgb color)
    {
        if ((uint)mx >= (uint)MapW || (uint)mz >= (uint)MapH) return;
        int i = Index(mx, mz);
        Heights[i] = height;
        Colors[i] = color;
    }

    public float SampleHeight(float mapX, float mapZ)
    {
        float x = Math.Clamp(mapX, 0, MapW - 1.001f);
        float z = Math.Clamp(mapZ, 0, MapH - 1.001f);
        int x0 = (int)x;
        int z0 = (int)z;
        float tx = x - x0;
        float tz = z - z0;
        float h00 = HeightAtMap(x0, z0);
        float h10 = HeightAtMap(x0 + 1, z0);
        float h01 = HeightAtMap(x0, z0 + 1);
        float h11 = HeightAtMap(x0 + 1, z0 + 1);
        float a = h00 + (h10 - h00) * tx;
        float b = h01 + (h11 - h01) * tx;
        return a + (b - a) * tz;
    }

    public Rgb SampleColor(float mapX, float mapZ)
    {
        int mx = Math.Clamp((int)MathF.Round(mapX), 0, MapW - 1);
        int mz = Math.Clamp((int)MathF.Round(mapZ), 0, MapH - 1);
        return ColorAtMap(mx, mz);
    }

    public float GroundHeight(int x, int z) => GroundHeightAt(x + 0.5f, z + 0.5f);

    public float GroundHeightAt(float x, float z) => SampleHeight(x * MapScale, z * MapScale);

    public bool InBounds(float x, float z) => x >= 0 && z >= 0 && x < SizeX && z < SizeZ;

    public bool HasLineOfSight(Vec3 a, Vec3 b)
    {
        var d = b - a;
        float dist = d.Length;
        if (dist < 0.2f) return true;
        int steps = Math.Max(4, (int)(dist * 1.5f));
        for (int i = 1; i < steps; i++)
        {
            float t = i / (float)steps;
            var p = a + d * t;
            if (p.Y < GroundHeightAt(p.X, p.Z) + 0.4f)
                return false;
        }
        return true;
    }

    public bool HitsTerrain(Vec3 p)
    {
        if (!InBounds(p.X, p.Z)) return true;
        return p.Y <= GroundHeightAt(p.X, p.Z) + 0.15f;
    }

    public void RecomputeMaxHeight()
    {
        float m = 1;
        for (int i = 0; i < Heights.Length; i++)
            if (Heights[i] > m) m = Heights[i];
        MaxHeight = m;
    }

    public void FlattenPad(int cx, int cz, int radius)
    {
        float h = GroundHeight(cx, cz);
        h = Math.Max(h, SeaLevel + 1.2f);
        for (int z = cz - radius; z <= cz + radius; z++)
        for (int x = cx - radius; x <= cx + radius; x++)
        {
            if ((uint)x >= (uint)SizeX || (uint)z >= (uint)SizeZ) continue;
            float dx = x - cx, dz = z - cz;
            if (dx * dx + dz * dz > radius * radius) continue;
            for (int oz = 0; oz < MapScale; oz++)
            for (int ox = 0; ox < MapScale; ox++)
            {
                int mx = x * MapScale + ox;
                int mz = z * MapScale + oz;
                SetMap(mx, mz, h, new Rgb(78, 82, 86));
            }
        }
        Props.RemoveAll(p => p.Kind == PropKind.Tree && Math.Abs(p.X - cx) <= radius + 1 && Math.Abs(p.Z - cz) <= radius + 1);
        Props.Add(new WorldProp
        {
            Kind = PropKind.Pad,
            X = cx,
            Z = cz,
            Width = radius * 2,
            Depth = radius * 2,
            Height = 1.2f,
            Color = new Rgb(90, 200, 220),
            Label = "BASE"
        });
        RecomputeMaxHeight();
    }
}
