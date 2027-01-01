namespace VoxelCopter.Entities;

public enum EnemyKind
{
    Turret,
    Tank,
    Chopper
}

public sealed class Enemy
{
    public EnemyKind Kind;
    public Vec3 Position;
    public Vec3 Velocity;
    public float Yaw;
    public float Health;
    public float MaxHealth;
    public float Cooldown;
    public string Tag = "";
    public bool Alive => Health > 0;
    public float RotorAngle;

    public static Enemy Create(EnemyKind kind, Vec3 pos, string tag)
    {
        float hp = kind switch
        {
            EnemyKind.Turret => 70,
            EnemyKind.Tank => 110,
            _ => 80
        };
        return new Enemy
        {
            Kind = kind,
            Position = pos,
            Health = hp,
            MaxHealth = hp,
            Tag = tag
        };
    }
}

public sealed class Projectile
{
    public Vec3 Position;
    public Vec3 Velocity;
    public float Damage;
    public float Life;
    public bool FromPlayer;
    public bool Explosive;
    public float Radius;
}

public sealed class Pickup
{
    public string Type = "fuel";
    public Vec3 Position;
    public bool Taken;
}

public sealed class Hostage
{
    public Vec3 Position;
    public bool Rescued;
    public bool Delivered;
}

public sealed class ConvoyTruck
{
    public Vec3 Position;
    public float Yaw;
    public float Health = 80;
    public bool Alive => Health > 0;
}

public sealed class Explosion
{
    public Vec3 Position;
    public float Life;
}
