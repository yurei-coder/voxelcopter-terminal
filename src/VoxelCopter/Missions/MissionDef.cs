using System.Text.Json.Serialization;

namespace VoxelCopter.Missions;

public sealed class WorldDef
{
    public int SizeX { get; set; } = 80;
    public int SizeY { get; set; } = 36;
    public int SizeZ { get; set; } = 80;
    public int Seed { get; set; } = 1;
    public int SeaLevel { get; set; } = 6;
    public string? Biome { get; set; } = "temperate";
    public bool Trees { get; set; } = true;
    public float TreeDensity { get; set; } = 0.03f;
    public int BaseX { get; set; } = 12;
    public int BaseZ { get; set; } = 12;
    public BuildingDef[]? Buildings { get; set; }
}

public sealed class BuildingDef
{
    public int X { get; set; }
    public int Z { get; set; }
    public int W { get; set; } = 6;
    public int D { get; set; } = 6;
    public int H { get; set; } = 6;
    public string? Kind { get; set; }
}

public sealed class Vec3Def
{
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
}

public sealed class EnemyDef
{
    public string Type { get; set; } = "turret";
    public float X { get; set; }
    public float Z { get; set; }
    public string? Tag { get; set; }
}

public sealed class PickupDef
{
    public string Type { get; set; } = "fuel";
    public float X { get; set; }
    public float Z { get; set; }
}

public sealed class HostageDef
{
    public float X { get; set; }
    public float Z { get; set; }
}

public sealed class WaypointDef
{
    public float X { get; set; }
    public float Z { get; set; }
    public float Radius { get; set; } = 6f;
}

public sealed class ObjectiveDef
{
    public string Type { get; set; } = "destroy";
    public string? Target { get; set; }
    public int Count { get; set; } = 1;
    public string? Label { get; set; }
    public float TimeLimit { get; set; }
    public WaypointDef[]? Waypoints { get; set; }
}

public sealed class ConvoyDef
{
    public float StartX { get; set; }
    public float StartZ { get; set; }
    public float EndX { get; set; }
    public float EndZ { get; set; }
    public float Speed { get; set; } = 3.2f;
    public int Trucks { get; set; } = 3;
}

public sealed class MissionDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Briefing { get; set; } = "";
    public int Reward { get; set; } = 250;
    public WorldDef World { get; set; } = new();
    public Vec3Def PlayerStart { get; set; } = new();
    public float PlayerYaw { get; set; }
    public ObjectiveDef[] Objectives { get; set; } = Array.Empty<ObjectiveDef>();
    public EnemyDef[] Enemies { get; set; } = Array.Empty<EnemyDef>();
    public PickupDef[] Pickups { get; set; } = Array.Empty<PickupDef>();
    public HostageDef[] Hostages { get; set; } = Array.Empty<HostageDef>();
    public ConvoyDef? Convoy { get; set; }
    public int Waves { get; set; }
    public float DefendSeconds { get; set; }
}

public sealed class CampaignNodeDef
{
    public string Id { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
    public string[] Unlocks { get; set; } = Array.Empty<string>();
}

public sealed class UpgradeDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public int MaxLevel { get; set; } = 3;
    public int[] Costs { get; set; } = Array.Empty<int>();
}

public sealed class CampaignDef
{
    public string Title { get; set; } = "VoxelCopter";
    public string StartMission { get; set; } = "";
    public CampaignNodeDef[] Nodes { get; set; } = Array.Empty<CampaignNodeDef>();
    public UpgradeDef[] Upgrades { get; set; } = Array.Empty<UpgradeDef>();
}

[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true, ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true)]
[JsonSerializable(typeof(MissionDef))]
[JsonSerializable(typeof(CampaignDef))]
[JsonSerializable(typeof(CampaignSave))]
internal partial class GameJsonContext : JsonSerializerContext
{
}

public sealed class CampaignSave
{
    public List<string> Completed { get; set; } = new();
    public List<string> Unlocked { get; set; } = new();
    public int Credits { get; set; }
    public Dictionary<string, int> Upgrades { get; set; } = new();
    public Dictionary<string, int> BestScores { get; set; } = new();
}
