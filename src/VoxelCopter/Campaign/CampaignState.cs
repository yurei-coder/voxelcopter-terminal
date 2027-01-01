using VoxelCopter.Missions;

namespace VoxelCopter.Campaign;

public sealed class CampaignState
{
    public CampaignDef Def { get; }
    public HashSet<string> Completed { get; } = new(StringComparer.Ordinal);
    public HashSet<string> Unlocked { get; } = new(StringComparer.Ordinal);
    public int Credits { get; set; }
    public Dictionary<string, int> UpgradeLevels { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> BestScores { get; } = new(StringComparer.Ordinal);

    public CampaignState(CampaignDef def)
    {
        Def = def;
        if (!string.IsNullOrEmpty(def.StartMission))
            Unlocked.Add(def.StartMission);
        foreach (var u in def.Upgrades)
            UpgradeLevels[u.Id] = 0;
    }

    public bool IsUnlocked(string id) => Unlocked.Contains(id);
    public bool IsCompleted(string id) => Completed.Contains(id);

    public int UpgradeLevel(string id) => UpgradeLevels.TryGetValue(id, out var n) ? n : 0;

    public void CompleteMission(string id, int score, int reward)
    {
        Completed.Add(id);
        Unlocked.Add(id);
        Credits += Math.Max(0, reward) + Math.Max(0, score / 10);
        if (!BestScores.TryGetValue(id, out var best) || score > best)
            BestScores[id] = score;

        var node = Def.Nodes.FirstOrDefault(n => n.Id == id);
        if (node?.Unlocks != null)
        {
            foreach (var next in node.Unlocks)
                Unlocked.Add(next);
        }
    }

    public bool TryBuyUpgrade(string id, out string error)
    {
        error = "";
        var def = Def.Upgrades.FirstOrDefault(u => u.Id == id);
        if (def == null)
        {
            error = "Unknown upgrade.";
            return false;
        }

        int level = UpgradeLevel(id);
        if (level >= def.MaxLevel)
        {
            error = "Already at max level.";
            return false;
        }

        int cost = level < def.Costs.Length ? def.Costs[level] : def.Costs.LastOrDefault();
        if (Credits < cost)
        {
            error = "Not enough credits.";
            return false;
        }

        Credits -= cost;
        UpgradeLevels[id] = level + 1;
        return true;
    }

    public CampaignSave ToSave() => new()
    {
        Completed = Completed.OrderBy(s => s).ToList(),
        Unlocked = Unlocked.OrderBy(s => s).ToList(),
        Credits = Credits,
        Upgrades = new Dictionary<string, int>(UpgradeLevels),
        BestScores = new Dictionary<string, int>(BestScores)
    };

    public static CampaignState FromSave(CampaignDef def, CampaignSave save)
    {
        var state = new CampaignState(def);
        state.Completed.Clear();
        state.Unlocked.Clear();
        foreach (var id in save.Completed) state.Completed.Add(id);
        foreach (var id in save.Unlocked) state.Unlocked.Add(id);
        if (!string.IsNullOrEmpty(def.StartMission))
            state.Unlocked.Add(def.StartMission);
        state.Credits = save.Credits;
        foreach (var kv in save.Upgrades)
            state.UpgradeLevels[kv.Key] = kv.Value;
        foreach (var kv in save.BestScores)
            state.BestScores[kv.Key] = kv.Value;
        return state;
    }
}
