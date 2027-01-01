using VoxelCopter.Entities;
using VoxelCopter.Missions;
using VoxelCopter.World;

namespace VoxelCopter.Tests;

public class WorldTests
{
    [Fact]
    public void GroundHeight_Interpolates()
    {
        var w = TerrainGenerator.Generate(new WorldDef { SizeX = 40, SizeZ = 40, Seed = 2, Trees = false, BaseX = -1, BaseZ = -1 });
        float a = w.GroundHeightAt(10f, 10f);
        float b = w.GroundHeightAt(10.5f, 10f);
        Assert.True(a > 0);
        Assert.InRange(Math.Abs(a - b), 0f, 6f);
    }

    [Fact]
    public void LineOfSight_BlockedByRidge()
    {
        var w = new HeightmapTerrain(16, 16, 1);
        for (int z = 0; z < 16; z++)
        for (int x = 0; x < 16; x++)
            w.SetMap(x, z, x == 6 ? 12f : 2f, VoxelCopter.Rendering.Rgb.White);
        w.RecomputeMaxHeight();
        Assert.False(w.HasLineOfSight(new Vec3(2, 3, 6.5f), new Vec3(10, 3, 6.5f)));
        Assert.True(w.HasLineOfSight(new Vec3(2, 14, 6.5f), new Vec3(10, 14, 6.5f)));
    }

    [Fact]
    public void HitsTerrain_WhenBelowSurface()
    {
        var w = new HeightmapTerrain(8, 8, 1);
        w.SetMap(3, 3, 5f, VoxelCopter.Rendering.Rgb.White);
        Assert.True(w.HitsTerrain(new Vec3(3.0f, 3.0f, 3.0f)));
        Assert.False(w.HitsTerrain(new Vec3(3.2f, 8f, 3.2f)));
    }
}
