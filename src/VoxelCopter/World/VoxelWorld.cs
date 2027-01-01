using VoxelCopter.Entities;

namespace VoxelCopter.World;

public sealed class VoxelWorld
{
    public int SizeX { get; }
    public int SizeY { get; }
    public int SizeZ { get; }
    public Voxel[] Data { get; }
    public int SeaLevel { get; set; } = 6;
    public int[,] Heightmap { get; }

    public VoxelWorld(int sizeX, int sizeY, int sizeZ)
    {
        SizeX = sizeX;
        SizeY = sizeY;
        SizeZ = sizeZ;
        Data = new Voxel[sizeX * sizeY * sizeZ];
        Heightmap = new int[sizeX, sizeZ];
    }

    public VoxelWorld Clone()
    {
        var copy = new VoxelWorld(SizeX, SizeY, SizeZ) { SeaLevel = SeaLevel };
        Array.Copy(Data, copy.Data, Data.Length);
        Array.Copy(Heightmap, copy.Heightmap, Heightmap.Length);
        return copy;
    }

    public void CopyFrom(VoxelWorld other)
    {
        if (other.SizeX != SizeX || other.SizeY != SizeY || other.SizeZ != SizeZ)
            throw new InvalidOperationException("World size mismatch.");
        Array.Copy(other.Data, Data, Data.Length);
        Array.Copy(other.Heightmap, Heightmap, Heightmap.Length);
        SeaLevel = other.SeaLevel;
    }

    private int Index(int x, int y, int z) => (y * SizeZ + z) * SizeX + x;

    public bool InBounds(int x, int y, int z) =>
        (uint)x < (uint)SizeX && (uint)y < (uint)SizeY && (uint)z < (uint)SizeZ;

    public Voxel Get(int x, int y, int z)
    {
        if (!InBounds(x, y, z)) return Voxel.Air;
        return Data[Index(x, y, z)];
    }

    public void Set(int x, int y, int z, Voxel v)
    {
        if (!InBounds(x, y, z)) return;
        Data[Index(x, y, z)] = v;
    }

    public void FillBox(int x0, int y0, int z0, int x1, int y1, int z1, Voxel v)
    {
        if (x0 > x1) (x0, x1) = (x1, x0);
        if (y0 > y1) (y0, y1) = (y1, y0);
        if (z0 > z1) (z0, z1) = (z1, z0);
        for (int y = y0; y <= y1; y++)
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
            Set(x, y, z, v);
    }

    public int GroundHeight(int x, int z)
    {
        if ((uint)x >= (uint)SizeX || (uint)z >= (uint)SizeZ) return 0;
        return Heightmap[x, z];
    }

    public float GroundHeightAt(float x, float z)
    {
        int ix = (int)MathF.Floor(x);
        int iz = (int)MathF.Floor(z);
        return GroundHeight(ix, iz);
    }

    public void RecomputeHeightmap()
    {
        for (int z = 0; z < SizeZ; z++)
        for (int x = 0; x < SizeX; x++)
        {
            int h = 0;
            for (int y = SizeY - 1; y >= 0; y--)
            {
                var v = Get(x, y, z);
                if (VoxelInfo.IsSolid(v))
                {
                    h = y;
                    break;
                }
            }
            Heightmap[x, z] = h;
        }
    }

    public bool Raycast(Vec3 origin, Vec3 dir, float maxDist, out Vec3 hit, out Voxel voxel, out Vec3 normal)
    {
        hit = origin;
        voxel = Voxel.Air;
        normal = Vec3.Up;
        dir = dir.Normalized();
        if (dir.LengthSq < 1e-8f) return false;

        float x = origin.X, y = origin.Y, z = origin.Z;
        int mapX = (int)MathF.Floor(x);
        int mapY = (int)MathF.Floor(y);
        int mapZ = (int)MathF.Floor(z);

        int stepX = dir.X > 0 ? 1 : -1;
        int stepY = dir.Y > 0 ? 1 : -1;
        int stepZ = dir.Z > 0 ? 1 : -1;

        float tDeltaX = dir.X != 0 ? MathF.Abs(1f / dir.X) : float.PositiveInfinity;
        float tDeltaY = dir.Y != 0 ? MathF.Abs(1f / dir.Y) : float.PositiveInfinity;
        float tDeltaZ = dir.Z != 0 ? MathF.Abs(1f / dir.Z) : float.PositiveInfinity;

        float tMaxX = dir.X > 0 ? (mapX + 1 - x) * tDeltaX : (x - mapX) * tDeltaX;
        float tMaxY = dir.Y > 0 ? (mapY + 1 - y) * tDeltaY : (y - mapY) * tDeltaY;
        float tMaxZ = dir.Z > 0 ? (mapZ + 1 - z) * tDeltaZ : (z - mapZ) * tDeltaZ;
        if (dir.X == 0) tMaxX = float.PositiveInfinity;
        if (dir.Y == 0) tMaxY = float.PositiveInfinity;
        if (dir.Z == 0) tMaxZ = float.PositiveInfinity;

        float t = 0;
        int lastAxis = 1;
        int maxSteps = SizeX + SizeY + SizeZ + 8;
        for (int i = 0; i < maxSteps && t <= maxDist; i++)
        {
            if (InBounds(mapX, mapY, mapZ))
            {
                var v = Get(mapX, mapY, mapZ);
                if (VoxelInfo.BlocksLos(v) && t > 0.05f)
                {
                    hit = origin + dir * t;
                    voxel = v;
                    normal = lastAxis switch
                    {
                        0 => new Vec3(-stepX, 0, 0),
                        1 => new Vec3(0, -stepY, 0),
                        _ => new Vec3(0, 0, -stepZ)
                    };
                    return true;
                }
            }

            if (tMaxX < tMaxY)
            {
                if (tMaxX < tMaxZ)
                {
                    t = tMaxX;
                    tMaxX += tDeltaX;
                    mapX += stepX;
                    lastAxis = 0;
                }
                else
                {
                    t = tMaxZ;
                    tMaxZ += tDeltaZ;
                    mapZ += stepZ;
                    lastAxis = 2;
                }
            }
            else
            {
                if (tMaxY < tMaxZ)
                {
                    t = tMaxY;
                    tMaxY += tDeltaY;
                    mapY += stepY;
                    lastAxis = 1;
                }
                else
                {
                    t = tMaxZ;
                    tMaxZ += tDeltaZ;
                    mapZ += stepZ;
                    lastAxis = 2;
                }
            }
        }

        return false;
    }

    public bool HasLineOfSight(Vec3 a, Vec3 b)
    {
        var d = b - a;
        float dist = d.Length;
        if (dist < 0.01f) return true;
        return !Raycast(a, d, dist - 0.4f, out _, out _, out _);
    }
}
