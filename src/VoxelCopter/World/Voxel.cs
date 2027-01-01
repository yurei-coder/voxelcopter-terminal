using VoxelCopter.Rendering;

namespace VoxelCopter.World;

public enum Voxel : byte
{
    Air = 0,
    Grass = 1,
    Dirt = 2,
    Rock = 3,
    Sand = 4,
    Water = 5,
    Snow = 6,
    Wood = 7,
    Leaves = 8,
    Concrete = 9,
    Brick = 10,
    Metal = 11,
    Glass = 12,
    Roof = 13,
    Pad = 14,
    HeliBody = 15,
    HeliGlass = 16,
    HeliRotor = 17,
    EnemyBody = 18,
    EnemyAccent = 19,
    Tank = 20,
    Turret = 21,
    Tracer = 22,
    Rocket = 23,
    Explosion = 24,
    PickupFuel = 25,
    PickupAmmo = 26,
    PickupArmor = 27,
    Hostage = 28,
    Convoy = 29,
    Beacon = 30,
    Mark = 31,
    DarkMetal = 32,
    WindowLit = 33
}

public static class VoxelInfo
{
    public static bool IsSolid(Voxel v) => v != Voxel.Air && v != Voxel.Water;
    public static bool IsOpaque(Voxel v) => v != Voxel.Air;
    public static bool BlocksLos(Voxel v) => v != Voxel.Air && v != Voxel.Water && v != Voxel.Leaves;

    public static Rgb Color(Voxel v) => v switch
    {
        Voxel.Grass => new Rgb(62, 132, 54),
        Voxel.Dirt => new Rgb(112, 78, 46),
        Voxel.Rock => new Rgb(118, 118, 124),
        Voxel.Sand => new Rgb(194, 176, 112),
        Voxel.Water => new Rgb(32, 86, 148),
        Voxel.Snow => new Rgb(226, 232, 238),
        Voxel.Wood => new Rgb(102, 68, 38),
        Voxel.Leaves => new Rgb(40, 110, 46),
        Voxel.Concrete => new Rgb(150, 150, 146),
        Voxel.Brick => new Rgb(148, 72, 58),
        Voxel.Metal => new Rgb(168, 176, 184),
        Voxel.Glass => new Rgb(90, 150, 190),
        Voxel.Roof => new Rgb(92, 48, 42),
        Voxel.Pad => new Rgb(70, 74, 78),
        Voxel.HeliBody => new Rgb(96, 196, 104),
        Voxel.HeliGlass => new Rgb(90, 200, 230),
        Voxel.HeliRotor => new Rgb(40, 40, 44),
        Voxel.EnemyBody => new Rgb(120, 48, 42),
        Voxel.EnemyAccent => new Rgb(200, 170, 50),
        Voxel.Tank => new Rgb(78, 86, 52),
        Voxel.Turret => new Rgb(90, 90, 70),
        Voxel.Tracer => new Rgb(255, 230, 90),
        Voxel.Rocket => new Rgb(220, 80, 40),
        Voxel.Explosion => new Rgb(255, 160, 40),
        Voxel.PickupFuel => new Rgb(40, 180, 70),
        Voxel.PickupAmmo => new Rgb(210, 180, 40),
        Voxel.PickupArmor => new Rgb(70, 140, 210),
        Voxel.Hostage => new Rgb(230, 200, 160),
        Voxel.Convoy => new Rgb(60, 90, 140),
        Voxel.Beacon => new Rgb(80, 220, 255),
        Voxel.Mark => new Rgb(255, 60, 60),
        Voxel.DarkMetal => new Rgb(48, 52, 58),
        Voxel.WindowLit => new Rgb(240, 210, 90),
        _ => new Rgb(255, 0, 255)
    };
}
