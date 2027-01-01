using System.Text.Json;

namespace VoxelCopter.Missions;

public static class ContentPaths
{
    public static string FindContentRoot()
    {
        var starts = new[]
        {
            AppContext.BaseDirectory,
            Directory.GetCurrentDirectory(),
            Path.Combine(Directory.GetCurrentDirectory(), "src", "VoxelCopter")
        };

        foreach (var start in starts)
        {
            var dir = start;
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
            {
                var candidate = Path.Combine(dir, "Content");
                if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, "campaign.json")))
                    return candidate;
                var nested = Path.Combine(dir, "src", "VoxelCopter", "Content");
                if (Directory.Exists(nested) && File.Exists(Path.Combine(nested, "campaign.json")))
                    return nested;
                dir = Directory.GetParent(dir)?.FullName ?? "";
            }
        }

        throw new DirectoryNotFoundException("Could not find Content/campaign.json. Run from the repo or publish output.");
    }
}

public static class MissionLoader
{
    public static CampaignDef LoadCampaign(string contentRoot)
    {
        var path = Path.Combine(contentRoot, "campaign.json");
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize(json, GameJsonContext.Default.CampaignDef)
               ?? throw new InvalidDataException("campaign.json is empty.");
    }

    public static MissionDef LoadMission(string contentRoot, string id)
    {
        var path = Path.Combine(contentRoot, "missions", id + ".json");
        if (!File.Exists(path))
            throw new FileNotFoundException($"Mission file not found: {path}");
        var json = File.ReadAllText(path);
        var def = JsonSerializer.Deserialize(json, GameJsonContext.Default.MissionDef)
                  ?? throw new InvalidDataException($"Mission {id} is empty.");
        if (string.IsNullOrWhiteSpace(def.Id)) def.Id = id;
        Validate(def);
        return def;
    }

    public static IReadOnlyList<MissionDef> LoadAllMissions(string contentRoot)
    {
        var dir = Path.Combine(contentRoot, "missions");
        var list = new List<MissionDef>();
        foreach (var file in Directory.GetFiles(dir, "*.json").OrderBy(f => f, StringComparer.Ordinal))
        {
            var json = File.ReadAllText(file);
            var def = JsonSerializer.Deserialize(json, GameJsonContext.Default.MissionDef)
                      ?? throw new InvalidDataException($"Invalid mission {file}");
            if (string.IsNullOrWhiteSpace(def.Id))
                def.Id = Path.GetFileNameWithoutExtension(file);
            Validate(def);
            list.Add(def);
        }
        return list;
    }

    public static void Validate(MissionDef def)
    {
        if (string.IsNullOrWhiteSpace(def.Id))
            throw new InvalidDataException("Mission id is required.");
        if (def.Objectives == null || def.Objectives.Length == 0)
            throw new InvalidDataException($"Mission {def.Id} has no objectives.");
        if (def.World.SizeX < 32 || def.World.SizeZ < 32)
            throw new InvalidDataException($"Mission {def.Id} world is too small.");
    }
}
