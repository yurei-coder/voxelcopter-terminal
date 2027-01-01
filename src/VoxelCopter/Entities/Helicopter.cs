using VoxelCopter.Campaign;
using VoxelCopter.Input;
using VoxelCopter.World;

namespace VoxelCopter.Entities;

public sealed class Helicopter
{
    public Vec3 Position;
    public Vec3 Velocity;
    public float Yaw;
    public float Collective = 0.55f;
    public float Fuel;
    public float Armor;
    public int GunAmmo;
    public int Rockets;
    public int HostagesAboard;
    public bool Landed;
    public bool WinchDown;
    public float GunCooldown;
    public float RocketCooldown;
    public float RotorAngle;
    public float Invuln;
    public float Bank;
    public Loadout Loadout;

    public Helicopter(Loadout loadout)
    {
        Loadout = loadout;
        Fuel = loadout.MaxFuel;
        Armor = loadout.MaxArmor;
        GunAmmo = loadout.MaxGunAmmo;
        Rockets = loadout.MaxRockets;
    }

    public Vec3 Forward => new(MathF.Sin(Yaw), 0, MathF.Cos(Yaw));
    public Vec3 Right => new(MathF.Cos(Yaw), 0, -MathF.Sin(Yaw));
    public bool Alive => Armor > 0 && Fuel > 0;
    public float Speed => Velocity.Length;
    public float HeadingDegrees
    {
        get
        {
            float d = Yaw * 180f / MathF.PI;
            d %= 360f;
            if (d < 0) d += 360f;
            return d;
        }
    }

    public void Resupply(float dt)
    {
        Fuel = Math.Min(Loadout.MaxFuel, Fuel + 28f * dt);
        Armor = Math.Min(Loadout.MaxArmor, Armor + 18f * dt);
        if (GunAmmo < Loadout.MaxGunAmmo) GunAmmo = Math.Min(Loadout.MaxGunAmmo, GunAmmo + (int)MathF.Ceiling(40 * dt));
        if (Rockets < Loadout.MaxRockets && Fuel > 1) Rockets = Math.Min(Loadout.MaxRockets, Rockets + (dt > 0.4f ? 1 : 0));
    }

    public void Tick(float dt, InputState input, HeightmapTerrain world, int baseX, int baseZ)
    {
        if (!Alive) return;
        GunCooldown = Math.Max(0, GunCooldown - dt);
        RocketCooldown = Math.Max(0, RocketCooldown - dt);
        Invuln = Math.Max(0, Invuln - dt);
        RotorAngle += dt * (Landed ? 8f : 28f);

        if (input.CollectiveUp) Collective = Math.Min(1f, Collective + 0.85f * dt);
        if (input.CollectiveDown) Collective = Math.Max(0f, Collective - 0.85f * dt);
        if (input.YawLeft) Yaw -= Loadout.YawRate * dt;
        if (input.YawRight) Yaw += Loadout.YawRate * dt;
        if (input.WinchToggle) WinchDown = !WinchDown;

        float bankTarget = 0f;
        if (input.StrafeLeft || input.YawLeft) bankTarget -= 1f;
        if (input.StrafeRight || input.YawRight) bankTarget += 1f;
        Bank += (bankTarget - Bank) * Math.Min(1f, 6f * dt);

        float ground = world.GroundHeightAt(Position.X, Position.Z) + 1.15f;

        if (Landed)
        {
            Velocity = Vec3.Zero;
            Position = Position.WithY(ground);
            bool onPad = Math.Abs(Position.X - baseX) <= 5 && Math.Abs(Position.Z - baseZ) <= 5;
            if (onPad) Resupply(dt);
            // Lift with collective, or by pushing forward so WASD starts a sortie.
            if ((input.CollectiveUp || input.Forward) && Collective < 0.7f)
                Collective = Math.Min(1f, Collective + 0.9f * dt);
            if ((input.CollectiveUp || input.Forward) && Collective > 0.58f)
                Landed = false;
            Fuel = Math.Max(0, Fuel - 1.2f * dt);
            return;
        }

        var accel = Vec3.Zero;
        if (input.Forward) accel += Forward * Loadout.Speed;
        if (input.Back) accel -= Forward * (Loadout.Speed * 0.7f);
        if (input.StrafeLeft) accel -= Right * (Loadout.Speed * 0.75f);
        if (input.StrafeRight) accel += Right * (Loadout.Speed * 0.75f);

        Velocity += accel * dt;
        float lift = (Collective - 0.5f) * 22f;
        Velocity = new Vec3(Velocity.X, Velocity.Y + (lift - 6.5f) * dt, Velocity.Z);

        float drag = MathF.Exp(-1.8f * dt);
        Velocity = new Vec3(Velocity.X * drag, Velocity.Y * MathF.Exp(-1.2f * dt), Velocity.Z * drag);

        float maxH = Loadout.Speed * 1.15f;
        float hspd = Velocity.LengthXZ;
        if (hspd > maxH)
        {
            float s = maxH / hspd;
            Velocity = new Vec3(Velocity.X * s, Velocity.Y, Velocity.Z * s);
        }
        Velocity = new Vec3(Velocity.X, Math.Clamp(Velocity.Y, -14f, 12f), Velocity.Z);

        Position += Velocity * dt;
        float ceiling = Math.Max(world.MaxHeight + 28f, 48f);
        Position = new Vec3(
            Math.Clamp(Position.X, 2, world.SizeX - 3),
            Math.Clamp(Position.Y, 1.2f, ceiling),
            Math.Clamp(Position.Z, 2, world.SizeZ - 3));

        ground = world.GroundHeightAt(Position.X, Position.Z) + 1.15f;
        float agl = Position.Y - ground;
        if (agl <= 0.15f)
        {
            float impact = MathF.Abs(Velocity.Y) + Velocity.LengthXZ * 0.35f;
            Position = Position.WithY(ground);
            if (impact < 7.5f && Collective < 0.52f)
            {
                Landed = true;
                Velocity = Vec3.Zero;
                WinchDown = false;
            }
            else
            {
                ApplyDamage(impact * 3.5f);
                Velocity = new Vec3(Velocity.X * 0.3f, 3.5f, Velocity.Z * 0.3f);
            }
        }

        float burn = 2.4f + Collective * 3.2f + Velocity.Length * 0.04f;
        Fuel = Math.Max(0, Fuel - burn * dt);
        if (Fuel <= 0)
            Collective = 0.2f;
    }

    public void ApplyDamage(float amount)
    {
        if (Invuln > 0 || amount <= 0) return;
        Armor = Math.Max(0, Armor - amount);
        Invuln = 0.25f;
    }
}
