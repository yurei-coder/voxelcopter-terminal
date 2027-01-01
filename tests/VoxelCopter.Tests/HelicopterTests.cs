using VoxelCopter.Campaign;
using VoxelCopter.Entities;
using VoxelCopter.Input;
using VoxelCopter.World;

namespace VoxelCopter.Tests;

public class HelicopterTests
{
    private static VoxelWorld FlatWorld()
    {
        var w = new VoxelWorld(32, 20, 32);
        for (int z = 0; z < 32; z++)
        for (int x = 0; x < 32; x++)
        {
            w.Set(x, 0, z, Voxel.Rock);
            w.Set(x, 1, z, Voxel.Grass);
            w.Set(x, 2, z, Voxel.Grass);
        }
        w.RecomputeHeightmap();
        return w;
    }

    [Fact]
    public void FuelBurnsWhileFlying()
    {
        var heli = new Helicopter(new Loadout())
        {
            Position = new Vec3(10, 10, 10),
            Landed = false,
            Collective = 0.6f
        };
        float before = heli.Fuel;
        heli.Tick(0.5f, new InputState(), FlatWorld(), 4, 4);
        Assert.True(heli.Fuel < before);
    }

    [Fact]
    public void YawChangesWithInput()
    {
        var heli = new Helicopter(new Loadout())
        {
            Position = new Vec3(10, 10, 10),
            Landed = false
        };
        heli.Tick(0.25f, new InputState { YawRight = true }, FlatWorld(), 4, 4);
        Assert.True(heli.Yaw > 0);
    }

    [Fact]
    public void LandingOnPad_Resupplies()
    {
        var world = FlatWorld();
        VoxelModels.StampPad(world, 8, 8, 4);
        world.RecomputeHeightmap();
        var heli = new Helicopter(new Loadout())
        {
            Position = new Vec3(8, world.GroundHeight(8, 8) + 1.05f, 8),
            Landed = true,
            Fuel = 10,
            Armor = 10,
            GunAmmo = 10,
            Rockets = 0
        };
        heli.Tick(1.0f, new InputState(), world, 8, 8);
        Assert.True(heli.Fuel > 10);
        Assert.True(heli.Armor > 10);
        Assert.True(heli.GunAmmo > 10);
    }

    [Fact]
    public void Damage_ReducesArmor()
    {
        var heli = new Helicopter(new Loadout());
        heli.ApplyDamage(25);
        Assert.Equal(75, heli.Armor);
    }
}
