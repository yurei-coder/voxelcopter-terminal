using VoxelCopter.Campaign;
using VoxelCopter.Entities;
using VoxelCopter.Input;
using VoxelCopter.World;

namespace VoxelCopter.Missions;

public enum MissionOutcome
{
    Running,
    Success,
    Failed
}

public sealed class MissionRuntime
{
    public MissionDef Def { get; }
    public VoxelWorld StaticWorld { get; }
    public VoxelWorld RenderWorld { get; }
    public Helicopter Player { get; }
    public List<Enemy> Enemies { get; } = new();
    public List<Projectile> Projectiles { get; } = new();
    public List<Pickup> Pickups { get; } = new();
    public List<Hostage> Hostages { get; } = new();
    public List<ConvoyTruck> Convoy { get; } = new();
    public List<Explosion> Explosions { get; } = new();
    public List<Vec3> Beacons { get; } = new();
    public MissionOutcome Outcome { get; private set; } = MissionOutcome.Running;
    public string FailReason { get; private set; } = "";
    public float Time { get; private set; }
    public int Score { get; private set; }
    public int Destroyed { get; private set; }
    public int HostagesDelivered { get; private set; }
    public int WaypointIndex { get; private set; }
    public float DefendTimer { get; private set; }
    public int Wave { get; private set; }
    public string StatusLine { get; private set; } = "";

    private readonly Random _rng;
    private Vec3 _convoyDir;
    private float _convoyTravel;
    private float _convoyLength;
    private int _baseX, _baseZ;
    private float _waveTimer;
    private readonly Loadout _loadout;

    public MissionRuntime(MissionDef def, Loadout loadout)
    {
        Def = def;
        _loadout = loadout;
        _rng = new Random(def.World.Seed * 31 + 7);
        StaticWorld = TerrainGenerator.Generate(def.World);
        RenderWorld = StaticWorld.Clone();
        _baseX = def.World.BaseX;
        _baseZ = def.World.BaseZ;
        Player = new Helicopter(loadout);
        float sx = def.PlayerStart.X;
        float sz = def.PlayerStart.Z;
        if (sx == 0 && sz == 0)
        {
            sx = _baseX;
            sz = _baseZ;
        }
        float sy = def.PlayerStart.Y > 0 ? def.PlayerStart.Y : StaticWorld.GroundHeightAt(sx, sz) + 1.1f;
        Player.Position = new Vec3(sx, sy, sz);
        Player.Yaw = def.PlayerYaw;
        Player.Landed = def.PlayerStart.Y <= 0;

        foreach (var e in def.Enemies)
            SpawnEnemy(ParseKind(e.Type), e.X, e.Z, e.Tag ?? e.Type);

        foreach (var p in def.Pickups)
        {
            float y = StaticWorld.GroundHeightAt(p.X, p.Z) + 1.2f;
            Pickups.Add(new Pickup { Type = p.Type, Position = new Vec3(p.X, y, p.Z) });
        }

        foreach (var h in def.Hostages)
        {
            float y = StaticWorld.GroundHeightAt(h.X, h.Z) + 1.1f;
            Hostages.Add(new Hostage { Position = new Vec3(h.X, y, h.Z) });
        }

        if (def.Convoy != null)
        {
            var c = def.Convoy;
            var start = new Vec3(c.StartX, 0, c.StartZ);
            var end = new Vec3(c.EndX, 0, c.EndZ);
            _convoyDir = (end - start).Normalized();
            _convoyLength = Vec3.DistanceXZ(start, end);
            int n = Math.Max(1, c.Trucks);
            for (int i = 0; i < n; i++)
            {
                var p = start - _convoyDir * (i * 4.5f);
                p = p.WithY(StaticWorld.GroundHeightAt(p.X, p.Z) + 1.1f);
                Convoy.Add(new ConvoyTruck { Position = p, Yaw = MathF.Atan2(_convoyDir.X, _convoyDir.Z) });
            }
        }

        foreach (var obj in def.Objectives)
        {
            if (obj.Waypoints == null) continue;
            foreach (var wp in obj.Waypoints)
            {
                float y = StaticWorld.GroundHeightAt(wp.X, wp.Z) + 6f;
                Beacons.Add(new Vec3(wp.X, y, wp.Z));
            }
        }

        DefendTimer = def.DefendSeconds > 0 ? def.DefendSeconds : 0;
        UpdateStatus();
    }

    public void Tick(float dt, InputState input)
    {
        if (Outcome != MissionOutcome.Running) return;
        Time += dt;
        Player.Tick(dt, input, StaticWorld, _baseX, _baseZ);

        if (input.FireGun) TryFireGun();
        if (input.FireRocket) TryFireRocket();

        UpdateEnemies(dt);
        UpdateProjectiles(dt);
        UpdatePickups();
        UpdateHostages();
        UpdateConvoy(dt);
        UpdateExplosions(dt);
        UpdateDefend(dt);
        CheckObjectives();
        UpdateStatus();

        if (!Player.Alive)
            Fail(Player.Fuel <= 0 ? "Out of fuel." : "Helicopter destroyed.");
    }

    public void PrepareRender()
    {
        RenderWorld.CopyFrom(StaticWorld);
        VoxelModels.Stamp(RenderWorld, VoxelModels.Helicopter, Player.Position.X, Player.Position.Y, Player.Position.Z, Player.Yaw, scale: 1.45f);
        VoxelModels.StampRotor(RenderWorld, Player.Position.X, Player.Position.Y, Player.Position.Z, Player.Yaw, Player.RotorAngle, Voxel.HeliRotor, 1.45f);

        foreach (var e in Enemies)
        {
            if (!e.Alive) continue;
            switch (e.Kind)
            {
                case EnemyKind.Turret:
                    VoxelModels.Stamp(RenderWorld, VoxelModels.Turret, e.Position.X, e.Position.Y, e.Position.Z, e.Yaw);
                    break;
                case EnemyKind.Tank:
                    VoxelModels.Stamp(RenderWorld, VoxelModels.Tank, e.Position.X, e.Position.Y, e.Position.Z, e.Yaw);
                    break;
                default:
                    VoxelModels.Stamp(RenderWorld, VoxelModels.EnemyChopper, e.Position.X, e.Position.Y, e.Position.Z, e.Yaw, scale: 1.35f);
                    VoxelModels.StampRotor(RenderWorld, e.Position.X, e.Position.Y, e.Position.Z, e.Yaw, e.RotorAngle, Voxel.EnemyAccent, 1.35f);
                    break;
            }
        }

        foreach (var t in Convoy)
        {
            if (!t.Alive) continue;
            VoxelModels.Stamp(RenderWorld, VoxelModels.ConvoyTruck, t.Position.X, t.Position.Y, t.Position.Z, t.Yaw);
        }

        foreach (var h in Hostages)
        {
            if (h.Rescued) continue;
            VoxelModels.Stamp(RenderWorld, VoxelModels.Hostage, h.Position.X, h.Position.Y, h.Position.Z, 0);
        }

        foreach (var p in Pickups)
        {
            if (p.Taken) continue;
            var v = p.Type switch
            {
                "ammo" => Voxel.PickupAmmo,
                "armor" => Voxel.PickupArmor,
                _ => Voxel.PickupFuel
            };
            int x = (int)p.Position.X, y = (int)p.Position.Y, z = (int)p.Position.Z;
            RenderWorld.Set(x, y, z, v);
            RenderWorld.Set(x, y + 1, z, v);
        }

        foreach (var pr in Projectiles)
        {
            int x = (int)pr.Position.X, y = (int)pr.Position.Y, z = (int)pr.Position.Z;
            RenderWorld.Set(x, y, z, pr.Explosive ? Voxel.Rocket : Voxel.Tracer);
        }

        foreach (var ex in Explosions)
        {
            int r = ex.Life > 0.25f ? 2 : 1;
            int cx = (int)ex.Position.X, cy = (int)ex.Position.Y, cz = (int)ex.Position.Z;
            for (int dy = -r; dy <= r; dy++)
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
            {
                if (dx * dx + dy * dy + dz * dz > r * r) continue;
                RenderWorld.Set(cx + dx, cy + dy, cz + dz, Voxel.Explosion);
            }
        }

        foreach (var b in Beacons)
        {
            int x = (int)b.X, z = (int)b.Z;
            int y0 = StaticWorld.GroundHeight(x, z) + 1;
            for (int y = y0; y < Math.Min(RenderWorld.SizeY - 1, y0 + 10); y++)
                RenderWorld.Set(x, y, z, Voxel.Beacon);
        }

        if (Player.WinchDown && !Player.Landed)
        {
            int x = (int)Player.Position.X, z = (int)Player.Position.Z;
            int yTop = (int)Player.Position.Y;
            int yBot = StaticWorld.GroundHeight(x, z) + 1;
            for (int y = yBot; y <= yTop; y++)
                RenderWorld.Set(x, y, z, Voxel.DarkMetal);
        }
    }

    public string ObjectiveSummary()
    {
        var parts = new List<string>();
        foreach (var obj in Def.Objectives)
            parts.Add(Describe(obj));
        return string.Join(" | ", parts);
    }

    private string Describe(ObjectiveDef obj)
    {
        string label = string.IsNullOrWhiteSpace(obj.Label) ? obj.Type : obj.Label!;
        return obj.Type switch
        {
            "destroy" => $"{label} {CountDestroyed(obj)}/{Need(obj)}",
            "rescue" => $"{label} {HostagesDelivered}/{Math.Max(obj.Count, Hostages.Count)}",
            "escort" => Convoy.Count == 0 ? label : $"{label} {(ConvoyArrived() ? "done" : "en route")}",
            "recon" => $"{label} {WaypointIndex}/{obj.Waypoints?.Length ?? 0}",
            "defend" => $"{label} {Math.Max(0, DefendTimer):0}s",
            _ => label
        };
    }

    private void TryFireGun()
    {
        if (Player.GunCooldown > 0 || Player.GunAmmo <= 0 || Player.Landed) return;
        Player.GunAmmo--;
        Player.GunCooldown = 0.08f;
        var dir = (Player.Forward + new Vec3(0, -0.04f, 0)).Normalized();
        Projectiles.Add(new Projectile
        {
            Position = Player.Position + Player.Forward * 3f + new Vec3(0, 0.6f, 0),
            Velocity = dir * 55f + Player.Velocity,
            Damage = _loadout.GunDamage,
            Life = 1.1f,
            FromPlayer = true
        });
    }

    private void TryFireRocket()
    {
        if (Player.RocketCooldown > 0 || Player.Rockets <= 0 || Player.Landed) return;
        Player.Rockets--;
        Player.RocketCooldown = 0.55f;
        var dir = (Player.Forward + new Vec3(0, -0.08f, 0)).Normalized();
        Projectiles.Add(new Projectile
        {
            Position = Player.Position + Player.Forward * 3f,
            Velocity = dir * 32f + Player.Velocity * 0.4f,
            Damage = _loadout.RocketDamage,
            Life = 2.4f,
            FromPlayer = true,
            Explosive = true,
            Radius = 5.5f
        });
    }

    private void UpdateEnemies(float dt)
    {
        foreach (var e in Enemies)
        {
            if (!e.Alive) continue;
            e.Cooldown = Math.Max(0, e.Cooldown - dt);
            e.RotorAngle += dt * 26f;
            var toPlayer = Player.Position - e.Position;
            float dist = toPlayer.Length;
            e.Yaw = MathF.Atan2(toPlayer.X, toPlayer.Z);

            if (e.Kind == EnemyKind.Tank)
            {
                var flat = new Vec3(toPlayer.X, 0, toPlayer.Z).Normalized();
                e.Position += flat * 3.4f * dt;
                e.Position = e.Position.WithY(StaticWorld.GroundHeightAt(e.Position.X, e.Position.Z) + 1.05f);
            }
            else if (e.Kind == EnemyKind.Chopper)
            {
                var desired = Player.Position + new Vec3(0, 2f, 0) - e.Forward() * 10f;
                var steer = (desired - e.Position);
                e.Velocity = Vec3.Lerp(e.Velocity, steer.Normalized() * 10f, 1f - MathF.Exp(-1.5f * dt));
                e.Position += e.Velocity * dt;
                e.Position = new Vec3(
                    Math.Clamp(e.Position.X, 3, StaticWorld.SizeX - 4),
                    Math.Clamp(e.Position.Y, StaticWorld.GroundHeightAt(e.Position.X, e.Position.Z) + 6f, StaticWorld.SizeY - 4),
                    Math.Clamp(e.Position.Z, 3, StaticWorld.SizeZ - 4));
            }
            else
            {
                e.Position = e.Position.WithY(StaticWorld.GroundHeightAt(e.Position.X, e.Position.Z) + 1.05f);
            }

            float range = e.Kind == EnemyKind.Turret ? 38f : e.Kind == EnemyKind.Tank ? 30f : 34f;
            if (e.Cooldown <= 0 && dist < range && Player.Alive)
            {
                var muzzle = e.Position + new Vec3(0, e.Kind == EnemyKind.Chopper ? 1f : 2.2f, 0);
                if (StaticWorld.HasLineOfSight(muzzle, Player.Position))
                {
                    var dir = (Player.Position - muzzle).Normalized();
                    float speed = e.Kind == EnemyKind.Tank ? 28f : 36f;
                    Projectiles.Add(new Projectile
                    {
                        Position = muzzle + dir * 2f,
                        Velocity = dir * speed,
                        Damage = e.Kind == EnemyKind.Tank ? 14f : 9f,
                        Life = 1.6f,
                        FromPlayer = false,
                        Explosive = e.Kind == EnemyKind.Tank,
                        Radius = e.Kind == EnemyKind.Tank ? 3f : 0
                    });
                    e.Cooldown = e.Kind == EnemyKind.Turret ? 0.7f : 1.1f;
                }
            }
        }
    }

    private void UpdateProjectiles(float dt)
    {
        for (int i = Projectiles.Count - 1; i >= 0; i--)
        {
            var p = Projectiles[i];
            p.Life -= dt;
            p.Position += p.Velocity * dt;
            bool hit = p.Life <= 0;
            if (!hit)
            {
                int x = (int)MathF.Floor(p.Position.X);
                int y = (int)MathF.Floor(p.Position.Y);
                int z = (int)MathF.Floor(p.Position.Z);
                if (!StaticWorld.InBounds(x, y, z) || VoxelInfo.IsSolid(StaticWorld.Get(x, y, z)))
                    hit = true;
            }

            if (!hit && p.FromPlayer)
            {
                foreach (var e in Enemies)
                {
                    if (!e.Alive) continue;
                    if (Vec3.Distance(p.Position, e.Position + new Vec3(0, 1.2f, 0)) < (p.Explosive ? 2.2f : 1.8f))
                    {
                        hit = true;
                        if (!p.Explosive) HurtEnemy(e, p.Damage);
                        break;
                    }
                }
            }
            else if (!hit && !p.FromPlayer)
            {
                if (Vec3.Distance(p.Position, Player.Position + new Vec3(0, 1f, 0)) < 2.0f)
                {
                    Player.ApplyDamage(p.Damage);
                    hit = true;
                }
                foreach (var t in Convoy)
                {
                    if (t.Alive && Vec3.Distance(p.Position, t.Position) < 2.2f)
                    {
                        t.Health -= p.Damage;
                        hit = true;
                    }
                }
            }

            if (hit)
            {
                if (p.Explosive) Explode(p.Position, p.Damage, p.Radius, p.FromPlayer);
                Projectiles.RemoveAt(i);
            }
        }
    }

    private void Explode(Vec3 pos, float damage, float radius, bool fromPlayer)
    {
        Explosions.Add(new Explosion { Position = pos, Life = 0.45f });
        if (fromPlayer)
        {
            foreach (var e in Enemies)
            {
                if (!e.Alive) continue;
                float d = Vec3.Distance(pos, e.Position);
                if (d < radius)
                    HurtEnemy(e, damage * (1f - d / radius));
            }
        }
        else
        {
            float d = Vec3.Distance(pos, Player.Position);
            if (d < radius) Player.ApplyDamage(damage * (1f - d / radius));
        }
    }

    private void HurtEnemy(Enemy e, float dmg)
    {
        if (!e.Alive) return;
        // Direct hits from guns handled here too
        e.Health -= dmg;
        if (e.Health <= 0)
        {
            e.Health = 0;
            Destroyed++;
            Score += e.Kind == EnemyKind.Tank ? 200 : e.Kind == EnemyKind.Chopper ? 250 : 150;
            Explosions.Add(new Explosion { Position = e.Position + new Vec3(0, 1, 0), Life = 0.5f });
        }
    }

    private void UpdatePickups()
    {
        foreach (var p in Pickups)
        {
            if (p.Taken) continue;
            bool close = Vec3.DistanceXZ(Player.Position, p.Position) < 3.2f;
            bool land = Player.Landed && close;
            bool winch = Player.WinchDown && close && Player.Position.Y - p.Position.Y < 8f;
            if (!land && !winch) continue;
            p.Taken = true;
            Score += 40;
            switch (p.Type)
            {
                case "ammo":
                    Player.GunAmmo = Math.Min(Player.Loadout.MaxGunAmmo, Player.GunAmmo + 120);
                    Player.Rockets = Math.Min(Player.Loadout.MaxRockets, Player.Rockets + 2);
                    break;
                case "armor":
                    Player.Armor = Math.Min(Player.Loadout.MaxArmor, Player.Armor + 35);
                    break;
                default:
                    Player.Fuel = Math.Min(Player.Loadout.MaxFuel, Player.Fuel + 30);
                    break;
            }
        }
    }

    private void UpdateHostages()
    {
        foreach (var h in Hostages)
        {
            if (h.Rescued) continue;
            bool close = Vec3.DistanceXZ(Player.Position, h.Position) < 3.4f;
            bool land = Player.Landed && close;
            bool winch = Player.WinchDown && close && MathF.Abs(Player.Position.Y - h.Position.Y) < 8f;
            if (land || winch)
            {
                h.Rescued = true;
                Player.HostagesAboard++;
                Score += 80;
            }
        }

        if (Player.Landed && Player.HostagesAboard > 0 &&
            Math.Abs(Player.Position.X - _baseX) <= 5 && Math.Abs(Player.Position.Z - _baseZ) <= 5)
        {
            HostagesDelivered += Player.HostagesAboard;
            Score += 150 * Player.HostagesAboard;
            foreach (var h in Hostages)
                if (h.Rescued) h.Delivered = true;
            Player.HostagesAboard = 0;
        }
    }

    private void UpdateConvoy(float dt)
    {
        if (Def.Convoy == null || Convoy.Count == 0) return;
        float speed = Def.Convoy.Speed;
        _convoyTravel += speed * dt;
        var start = new Vec3(Def.Convoy.StartX, 0, Def.Convoy.StartZ);
        for (int i = 0; i < Convoy.Count; i++)
        {
            var t = Convoy[i];
            if (!t.Alive) continue;
            float dist = Math.Clamp(_convoyTravel - i * 4.5f, 0, _convoyLength);
            var p = start + _convoyDir * dist;
            t.Position = new Vec3(p.X, StaticWorld.GroundHeightAt(p.X, p.Z) + 1.1f, p.Z);
            t.Yaw = MathF.Atan2(_convoyDir.X, _convoyDir.Z);
        }

        if (Convoy.Any(t => !t.Alive))
            Fail("Convoy lost.");
    }

    private bool ConvoyArrived()
    {
        if (Def.Convoy == null || Convoy.Count == 0) return false;
        var end = new Vec3(Def.Convoy.EndX, 0, Def.Convoy.EndZ);
        return Convoy.Where(t => t.Alive).All(t => Vec3.DistanceXZ(t.Position, end) < 6f)
               && Convoy.All(t => t.Alive);
    }

    private void UpdateExplosions(float dt)
    {
        for (int i = Explosions.Count - 1; i >= 0; i--)
        {
            Explosions[i].Life -= dt;
            if (Explosions[i].Life <= 0) Explosions.RemoveAt(i);
        }
    }

    private void UpdateDefend(float dt)
    {
        bool defend = Def.Objectives.Any(o => o.Type == "defend");
        if (!defend) return;
        DefendTimer -= dt;
        _waveTimer -= dt;
        if (_waveTimer <= 0 && Wave < Math.Max(1, Def.Waves))
        {
            Wave++;
            _waveTimer = 12f;
            SpawnWave(Wave);
        }
        if (DefendTimer <= 0 && Enemies.All(e => !e.Alive || e.Kind == EnemyKind.Turret && e.Tag == "base-guard"))
        {
            // success checked in CheckObjectives
        }
    }

    private void SpawnWave(int wave)
    {
        int n = 2 + wave;
        for (int i = 0; i < n; i++)
        {
            float ang = (float)(_rng.NextDouble() * Math.PI * 2);
            float rad = 28 + wave * 2;
            float x = Math.Clamp(_baseX + MathF.Cos(ang) * rad, 6, StaticWorld.SizeX - 7);
            float z = Math.Clamp(_baseZ + MathF.Sin(ang) * rad, 6, StaticWorld.SizeZ - 7);
            var kind = i % 3 == 0 ? EnemyKind.Chopper : i % 2 == 0 ? EnemyKind.Tank : EnemyKind.Turret;
            SpawnEnemy(kind, x, z, "wave");
        }
    }

    private void CheckObjectives()
    {
        foreach (var obj in Def.Objectives)
        {
            if (obj.TimeLimit > 0 && Time > obj.TimeLimit)
            {
                Fail("Time limit exceeded.");
                return;
            }
        }

        if (Def.Objectives.Any(o => o.Type == "recon"))
        {
            var recon = Def.Objectives.First(o => o.Type == "recon");
            var wps = recon.Waypoints ?? Array.Empty<WaypointDef>();
            if (WaypointIndex < wps.Length)
            {
                var wp = wps[WaypointIndex];
                if (Vec3.DistanceXZ(Player.Position, new Vec3(wp.X, 0, wp.Z)) <= wp.Radius)
                {
                    WaypointIndex++;
                    Score += 100;
                    if (Beacons.Count > 0) Beacons.RemoveAt(0);
                }
            }
        }

        bool all = true;
        foreach (var obj in Def.Objectives)
        {
            bool done = obj.Type switch
            {
                "destroy" => CountDestroyed(obj) >= Need(obj),
                "rescue" => HostagesDelivered >= Math.Max(obj.Count, Hostages.Count) && Hostages.Count > 0,
                "escort" => ConvoyArrived(),
                "recon" => WaypointIndex >= (obj.Waypoints?.Length ?? 0),
                "defend" => DefendTimer <= 0 && Player.Alive,
                _ => false
            };
            if (!done) all = false;
        }

        if (all)
        {
            Outcome = MissionOutcome.Success;
            Score += 500 + (int)Math.Max(0, 300 - Time);
            Score += (int)Player.Armor * 2;
        }
    }

    private int CountDestroyed(ObjectiveDef obj)
    {
        if (string.IsNullOrEmpty(obj.Target) || obj.Target == "any")
            return Destroyed;
        return Enemies.Count(e => !e.Alive && (e.Tag == obj.Target || KindName(e.Kind) == obj.Target));
    }

    private static int Need(ObjectiveDef obj) => Math.Max(1, obj.Count);

    private void SpawnEnemy(EnemyKind kind, float x, float z, string tag)
    {
        float y = StaticWorld.GroundHeightAt(x, z) + 1.05f;
        if (kind == EnemyKind.Chopper) y += 10f;
        Enemies.Add(Enemy.Create(kind, new Vec3(x, y, z), tag));
    }

    private void Fail(string reason)
    {
        if (Outcome != MissionOutcome.Running) return;
        Outcome = MissionOutcome.Failed;
        FailReason = reason;
    }

    private void UpdateStatus()
    {
        StatusLine = ObjectiveSummary();
    }

    private static EnemyKind ParseKind(string t) => t.ToLowerInvariant() switch
    {
        "tank" => EnemyKind.Tank,
        "chopper" or "heli" => EnemyKind.Chopper,
        _ => EnemyKind.Turret
    };

    private static string KindName(EnemyKind k) => k switch
    {
        EnemyKind.Tank => "tank",
        EnemyKind.Chopper => "chopper",
        _ => "turret"
    };

    // Gun hits: apply damage when projectile removed near enemy
    public void ApplyGunHits()
    {
        // kept for tests that fire then tick
    }
}

internal static class EnemyExt
{
    public static Vec3 Forward(this Enemy e) => new(MathF.Sin(e.Yaw), 0, MathF.Cos(e.Yaw));
}
