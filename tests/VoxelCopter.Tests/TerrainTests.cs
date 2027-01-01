using VoxelCopter.Missions;
using VoxelCopter.World;

namespace VoxelCopter.Tests;

public class TerrainTests
{
    [Fact]
    public void Generate_ProducesReliefWaterAndPad()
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

        float min = world.Heights.Min();
        float max = world.Heights.Max();
        Assert.True(max - min > 6f);
        Assert.Contains(world.Heights, h => h <= world.SeaLevel + 0.05f);
        Assert.Contains(world.Props, p => p.Kind == PropKind.Pad);
        Assert.True(world.GroundHeight(12, 12) >= world.SeaLevel);
    }

    [Fact]
    public void SameSeed_IsDeterministic()
    {
        var def = new WorldDef { SizeX = 40, SizeY = 24, SizeZ = 40, Seed = 99, Trees = false, BaseX = 8, BaseZ = 8 };
        var a = TerrainGenerator.Generate(def);
        var b = TerrainGenerator.Generate(def);
        Assert.Equal(a.Heights, b.Heights);
    }

    [Fact]
    public void Heightmap_IsSmoothlySampleable()
    {
        var world = TerrainGenerator.GenerateAttract(3);
        float h0 = world.GroundHeightAt(20.1f, 20.1f);
        float h1 = world.GroundHeightAt(20.4f, 20.2f);
        Assert.True(Math.Abs(h0 - h1) < 4f);
        Assert.True(world.MapW >= world.SizeX * 2);
        float prev = world.GroundHeightAt(8f, 18f);
        for (float x = 8.25f; x < 40f; x += 0.25f)
        {
            float h = world.GroundHeightAt(x, 18f);
            Assert.True(Math.Abs(h - prev) < 2.5f);
            prev = h;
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
