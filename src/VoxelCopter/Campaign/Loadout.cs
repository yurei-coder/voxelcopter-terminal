namespace VoxelCopter.Campaign;

public sealed class Loadout
{
    public float MaxFuel { get; init; } = 100f;
    public float MaxArmor { get; init; } = 100f;
    public int MaxGunAmmo { get; init; } = 400;
    public int MaxRockets { get; init; } = 8;
    public float GunDamage { get; init; } = 12f;
    public float RocketDamage { get; init; } = 55f;
    public float Speed { get; init; } = 18f;
    public float YawRate { get; init; } = 2.2f;

    public static Loadout FromCampaign(CampaignState state)
    {
        int armor = state.UpgradeLevel("armor");
        int fuel = state.UpgradeLevel("fuel");
        int guns = state.UpgradeLevel("guns");
        int rockets = state.UpgradeLevel("rockets");
        int engine = state.UpgradeLevel("engine");
        return new Loadout
        {
            MaxArmor = 100f + armor * 25f,
            MaxFuel = 100f + fuel * 20f,
            MaxGunAmmo = 400 + guns * 80,
            GunDamage = 12f + guns * 3f,
            MaxRockets = 8 + rockets * 2,
            RocketDamage = 55f + rockets * 10f,
            Speed = 18f + engine * 2.2f,
            YawRate = 2.2f + engine * 0.15f
        };
    }
}
