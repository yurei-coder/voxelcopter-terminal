using VoxelCopter.Missions;
using VoxelCopter.World;

namespace VoxelCopter.Tests;

public class TerrainTests
{
    [Fact]
    public void Generate_ProducesSolidTerrainAndWater()
    {
        var world = TerrainGenerator.Generate(new WorldDef
        {
            SizeX = 48,
            SizeY = 28,
            SizeZ = 48,
            Seed = 5,
            SeaLevel = 6,
            Biome = "coastal",
            Trees = true,
            TreeDensity = 0.04f,
            BaseX = 12,
            BaseZ = 12
        });

        int solid = 0, water = 0, air = 0;
        foreach (var v in world.Data)
        {
            if (v == Voxel.Air) air++;
            else if (v == Voxel.Water) water++;
            else solid++;
        }

        Assert.True(solid > 500);
        Assert.True(air > 500);
        Assert.True(water > 0);
        int padY = world.GroundHeight(12, 12);
        var top = world.Get(12, padY, 12);
        Assert.True(top is Voxel.Pad or Voxel.Beacon);
        Assert.Equal(Voxel.Pad, world.Get(12, padY - (top == Voxel.Beacon ? 1 : 0), 12));
    }

    [Fact]
    public void SameSeed_IsDeterministic()
    {
        var def = new WorldDef { SizeX = 40, SizeY = 24, SizeZ = 40, Seed = 99, Trees = false, BaseX = 8, BaseZ = 8 };
        var a = TerrainGenerator.Generate(def);
        var b = TerrainGenerator.Generate(def);
        Assert.Equal(a.Data, b.Data);
    }

    [Fact]
    public void Heightmap_MatchesHighestSolid()
    {
        var world = TerrainGenerator.GenerateAttract(3);
        for (int z = 0; z < world.SizeZ; z += 7)
        for (int x = 0; x < world.SizeX; x += 7)
        {
            int h = world.GroundHeight(x, z);
            Assert.True(VoxelInfo.IsSolid(world.Get(x, h, z)) || world.Get(x, h, z) == Voxel.Pad);
        }
    }

    [Fact]
    public void Noise_StaysInUnitRange()
    {
        for (int i = 0; i < 50; i++)
        {
            float n = Noise.Fbm(i * 0.17f, i * 0.11f, 4);
            Assert.InRange(n, 0f, 1f);
        }
    }
}
