using VoxelCopter.Missions;
using VoxelCopter.Rendering;
using VoxelCopter.World;

namespace VoxelCopter.Tests;

public class RenderTests
{
    [Fact]
    public void VoxelSpace_FillsFramebuffer()
    {
        var terrain = TerrainGenerator.GenerateAttract(4);
        var cam = new VoxelSpaceCamera
        {
            X = 30,
            Z = 30,
            Height = terrain.GroundHeightAt(30, 30) + 12f,
            Yaw = 0.6f,
            Horizon = 28,
            Far = 90
        };
        var fb = new FrameBuffer(80, 48);
        new VoxelSpaceRenderer().Render(terrain, cam, fb, 0.2f);
        int unique = fb.Pixels.Select(p => (p.R, p.G, p.B)).Distinct().Count();
        Assert.True(unique > 20);
        Assert.Contains(fb.Pixels, p => p.G > p.R && p.G > 40);
    }

    [Fact]
    public void VoxelSpace_LooksAlongHelicopterForward()
    {
        var terrain = new HeightmapTerrain(64, 64, 64, 64);
        terrain.SeaLevel = 0;
        for (int z = 0; z < 64; z++)
        for (int x = 0; x < 64; x++)
            terrain.SetMap(x, z, 4f, new Rgb(40, 120, 50));

        // A tall red ridge straight ahead of yaw 0, which faces +Z.
        for (int z = 28; z < 34; z++)
        for (int x = 28; x < 36; x++)
            terrain.SetMap(x, z, 28f, new Rgb(220, 30, 30));
        terrain.RecomputeMaxHeight();
        terrain.BuildMips();

        var cam = new VoxelSpaceCamera
        {
            X = 32,
            Z = 16,
            Height = 12,
            Yaw = 0,
            Pitch = -0.1f,
            Horizon = 20,
            Far = 80,
            Scale = 80
        };
        var fb = new FrameBuffer(80, 48);
        new VoxelSpaceRenderer().Render(terrain, cam, fb, 0);
        Assert.Contains(fb.Pixels, p => p.R > 140 && p.R > p.G + 40);
    }

    [Fact]
    public void HalfBlockBlit_QuantizesColour()
    {
        var fb = new FrameBuffer(2, 2);
        fb.Set(0, 0, new Rgb(17, 34, 51));
        fb.Set(0, 1, new Rgb(200, 10, 9));
        var cells = new CellBuffer(2, 1);
        cells.FromFrame(fb);
        Assert.Equal(new Rgb(16, 32, 48), cells[0, 0].Fg);
        Assert.Equal(new Rgb(200, 8, 8), cells[0, 0].Bg);
    }

    [Fact]
    public void Canvas_BlendAndAddStayInRange()
    {
        var fb = new FrameBuffer(2, 2);
        fb.Clear(new Rgb(10, 20, 30));
        fb.Blend(0, 0, new Rgb(110, 120, 130), 0.5f);
        Assert.Equal(new Rgb(60, 70, 80), fb.Get(0, 0));
        fb.Add(1, 1, new Rgb(250, 250, 250));
        Assert.Equal(new Rgb(255, 255, 255), fb.Get(1, 1));
        fb.FinishScene();
        Assert.True(fb.Get(0, 0).R <= 60);
    }
}
