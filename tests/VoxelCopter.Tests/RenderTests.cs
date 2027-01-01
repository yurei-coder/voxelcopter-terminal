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
}
