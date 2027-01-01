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
/// Gameplay coordinates stay in mission units; the visual map is a large
/// smoothly filtered grid sampled with bilinear interpolation and mip LODs.
/// </summary>
public sealed class HeightmapTerrain
{
    public int SizeX { get; }
    public int SizeZ { get; }
    public int MapW { get; }
    public int MapH { get; }
    public float MapScaleX { get; }
    public float MapScaleZ { get; }
    public float SeaLevel { get; set; }
    public float MaxHeight { get; private set; }
    public float[] Heights { get; }
    public Rgb[] Colors { get; }
    public List<WorldProp> Props { get; } = new();

    private readonly List<MipLevel> _mips = new();

    public HeightmapTerrain(int sizeX, int sizeZ, int mapScale = 3)
        : this(sizeX, sizeZ, sizeX * Math.Max(1, mapScale), sizeZ * Math.Max(1, mapScale))
    {
    }

    public HeightmapTerrain(int sizeX, int sizeZ, int mapW, int mapH)
    {
        SizeX = sizeX;
        SizeZ = sizeZ;
        MapW = Math.Max(8, mapW);
        MapH = Math.Max(8, mapH);
        MapScaleX = MapW / (float)SizeX;
        MapScaleZ = MapH / (float)SizeZ;
        Heights = new float[MapW * MapH];
        Colors = new Rgb[MapW * MapH];
    }

    public int Index(int mx, int mz) => mz * MapW + mx;

    public float ToMapX(float gameX) => gameX * MapScaleX;
    public float ToMapZ(float gameZ) => gameZ * MapScaleZ;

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

    public float SampleHeight(float mapX, float mapZ) => SampleHeightLod(mapX, mapZ, 0);

    public Rgb SampleColor(float mapX, float mapZ) => SampleColorLod(mapX, mapZ, 0);

    public float SampleHeightLod(float mapX, float mapZ, int lod)
    {
        EnsureMips();
        lod = Math.Clamp(lod, 0, _mips.Count - 1);
        var mip = _mips[lod];
        float scale = MapW / (float)mip.W;
        return SampleHeightGrid(mip.Heights, mip.W, mip.H, mapX / scale, mapZ / scale);
    }

    public Rgb SampleColorLod(float mapX, float mapZ, int lod)
    {
        EnsureMips();
        lod = Math.Clamp(lod, 0, _mips.Count - 1);
        var mip = _mips[lod];
        float scale = MapW / (float)mip.W;
        return SampleColorGrid(mip.Colors, mip.W, mip.H, mapX / scale, mapZ / scale);
    }

    public float GroundHeight(int x, int z) => GroundHeightAt(x + 0.5f, z + 0.5f);

    public float GroundHeightAt(float x, float z) => SampleHeight(ToMapX(x), ToMapZ(z));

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

    public void BuildMips()
    {
        _mips.Clear();
        _mips.Add(new MipLevel(MapW, MapH, Heights, Colors));
        int w = MapW, h = MapH;
        float[] srcH = Heights;
        Rgb[] srcC = Colors;
        while (w >= 16 && h >= 16)
        {
            int nw = Math.Max(1, w / 2);
            int nh = Math.Max(1, h / 2);
            var nhgt = new float[nw * nh];
            var ncol = new Rgb[nw * nh];
            for (int z = 0; z < nh; z++)
            for (int x = 0; x < nw; x++)
            {
                int x0 = Math.Min(w - 1, x * 2);
                int z0 = Math.Min(h - 1, z * 2);
                int x1 = Math.Min(w - 1, x0 + 1);
                int z1 = Math.Min(h - 1, z0 + 1);
                float h00 = srcH[z0 * w + x0];
                float h10 = srcH[z0 * w + x1];
                float h01 = srcH[z1 * w + x0];
                float h11 = srcH[z1 * w + x1];
                nhgt[z * nw + x] = (h00 + h10 + h01 + h11) * 0.25f;
                var c00 = srcC[z0 * w + x0];
                var c10 = srcC[z0 * w + x1];
                var c01 = srcC[z1 * w + x0];
                var c11 = srcC[z1 * w + x1];
                ncol[z * nw + x] = new Rgb(
                    (byte)((c00.R + c10.R + c01.R + c11.R) / 4),
                    (byte)((c00.G + c10.G + c01.G + c11.G) / 4),
                    (byte)((c00.B + c10.B + c01.B + c11.B) / 4));
            }
            _mips.Add(new MipLevel(nw, nh, nhgt, ncol));
            srcH = nhgt;
            srcC = ncol;
            w = nw;
            h = nh;
        }
    }

    public void FlattenPad(int cx, int cz, int radius)
    {
        float h = GroundHeight(cx, cz);
        h = Math.Max(h, SeaLevel + 1.2f);
        int rMapX = Math.Max(2, (int)(radius * MapScaleX));
        int rMapZ = Math.Max(2, (int)(radius * MapScaleZ));
        int mx0 = (int)ToMapX(cx);
        int mz0 = (int)ToMapZ(cz);
        for (int mz = mz0 - rMapZ; mz <= mz0 + rMapZ; mz++)
        for (int mx = mx0 - rMapX; mx <= mx0 + rMapX; mx++)
        {
            float dx = (mx - mx0) / (float)rMapX;
            float dz = (mz - mz0) / (float)rMapZ;
            float d = dx * dx + dz * dz;
            if (d > 1f) continue;
            float blend = d < 0.72f ? 1f : 1f - (d - 0.72f) / 0.28f;
            float old = HeightAtMap(mx, mz);
            float nh = old + (h - old) * blend;
            var pad = new Rgb(86, 90, 94);
            var oldC = ColorAtMap(mx, mz);
            SetMap(mx, mz, nh, Rgb.Lerp(oldC, pad, blend));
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
        BuildMips();
    }

    private void EnsureMips()
    {
        if (_mips.Count == 0) BuildMips();
    }

    private static float SampleHeightGrid(float[] data, int w, int h, float x, float z)
    {
        x = Math.Clamp(x, 0, w - 1.001f);
        z = Math.Clamp(z, 0, h - 1.001f);
        int x0 = (int)x;
        int z0 = (int)z;
        float tx = x - x0;
        float tz = z - z0;
        int x1 = Math.Min(w - 1, x0 + 1);
        int z1 = Math.Min(h - 1, z0 + 1);
        float h00 = data[z0 * w + x0];
        float h10 = data[z0 * w + x1];
        float h01 = data[z1 * w + x0];
        float h11 = data[z1 * w + x1];
        float a = h00 + (h10 - h00) * tx;
        float b = h01 + (h11 - h01) * tx;
        return a + (b - a) * tz;
    }

    private static Rgb SampleColorGrid(Rgb[] data, int w, int h, float x, float z)
    {
        x = Math.Clamp(x, 0, w - 1.001f);
        z = Math.Clamp(z, 0, h - 1.001f);
        int x0 = (int)x;
        int z0 = (int)z;
        float tx = x - x0;
        float tz = z - z0;
        int x1 = Math.Min(w - 1, x0 + 1);
        int z1 = Math.Min(h - 1, z0 + 1);
        var c00 = data[z0 * w + x0];
        var c10 = data[z0 * w + x1];
        var c01 = data[z1 * w + x0];
        var c11 = data[z1 * w + x1];
        var a = Rgb.Lerp(c00, c10, tx);
        var b = Rgb.Lerp(c01, c11, tx);
        return Rgb.Lerp(a, b, tz);
    }

    private readonly record struct MipLevel(int W, int H, float[] Heights, Rgb[] Colors);
}
