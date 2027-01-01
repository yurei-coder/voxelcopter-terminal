using System.Text.Json;
using VoxelCopter.Missions;

namespace VoxelCopter.Campaign;

public static class SaveSystem
{
    public static string DefaultPath()
    {
        var env = Environment.GetEnvironmentVariable("VOXELCOPTER_SAVE");
        if (!string.IsNullOrWhiteSpace(env)) return env;
        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(root))
            root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".voxelcopter");
        return Path.Combine(root, "VoxelCopter", "save.json");
    }

    public static void Save(CampaignState state, string? path = null)
    {
        path ??= DefaultPath();
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var json = JsonSerializer.Serialize(state.ToSave(), GameJsonContext.Default.CampaignSave);
        File.WriteAllText(path, json);
    }

    public static CampaignState LoadOrNew(CampaignDef def, string? path = null)
    {
        path ??= DefaultPath();
        if (!File.Exists(path)) return new CampaignState(def);
        try
        {
            var json = File.ReadAllText(path);
            var save = JsonSerializer.Deserialize(json, GameJsonContext.Default.CampaignSave);
            if (save == null) return new CampaignState(def);
            return CampaignState.FromSave(def, save);
        }
        catch
        {
            return new CampaignState(def);
        }
    }
}
