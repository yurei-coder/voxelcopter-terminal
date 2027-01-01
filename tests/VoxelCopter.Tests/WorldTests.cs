using VoxelCopter.Entities;
using VoxelCopter.World;

namespace VoxelCopter.Tests;

public class WorldTests
{
    [Fact]
    public void SetGet_RoundTrip()
    {
        var w = new VoxelWorld(8, 8, 8);
        w.Set(3, 4, 5, Voxel.Brick);
        Assert.Equal(Voxel.Brick, w.Get(3, 4, 5));
        Assert.Equal(Voxel.Air, w.Get(-1, 0, 0));
    }

    [Fact]
    public void Raycast_HitsSolidVoxel()
    {
        var w = new VoxelWorld(16, 16, 16);
        w.Set(8, 4, 8, Voxel.Rock);
        bool hit = w.Raycast(new Vec3(2, 4.5f, 8.5f), new Vec3(1, 0, 0), 20, out _, out var vox, out _);
        Assert.True(hit);
        Assert.Equal(Voxel.Rock, vox);
    }

    [Fact]
    public void LineOfSight_BlockedByWall()
    {
        var w = new VoxelWorld(16, 16, 16);
        for (int y = 0; y < 8; y++)
            w.Set(6, y, 6, Voxel.Concrete);
        Assert.False(w.HasLineOfSight(new Vec3(2, 3, 6.5f), new Vec3(10, 3, 6.5f)));
        Assert.True(w.HasLineOfSight(new Vec3(2, 3, 2.5f), new Vec3(2, 3, 10.5f)));
    }

    [Fact]
    public void Clone_IsIndependent()
    {
        var w = new VoxelWorld(4, 4, 4);
        w.Set(1, 1, 1, Voxel.Sand);
        var c = w.Clone();
        c.Set(1, 1, 1, Voxel.Water);
        Assert.Equal(Voxel.Sand, w.Get(1, 1, 1));
    }
}
