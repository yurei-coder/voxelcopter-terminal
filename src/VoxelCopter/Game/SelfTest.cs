using VoxelCopter.Campaign;
using VoxelCopter.Input;
using VoxelCopter.Missions;
using VoxelCopter.World;

namespace VoxelCopter.Game;

public static class SelfTest
{
    public static int Run(string contentRoot)
    {
        var campaign = MissionLoader.LoadCampaign(contentRoot);
        var missions = MissionLoader.LoadAllMissions(contentRoot);
        if (missions.Count < 6)
            throw new InvalidOperationException($"Expected at least 6 missions, found {missions.Count}.");
        if (campaign.Nodes.Length < 6)
            throw new InvalidOperationException("Campaign map needs at least 6 nodes.");

        foreach (var m in missions)
        {
            var world = TerrainGenerator.Generate(m.World);
            if (world.SizeX != m.World.SizeX && m.World.SizeX >= 32)
            {
                // generator clamps; still must be playable
            }
            int solid = 0;
            for (int i = 0; i < world.Data.Length; i++)
                if (world.Data[i] != Voxel.Air) solid++;
            if (solid < 100) throw new InvalidOperationException($"Mission {m.Id} generated an empty world.");

            var runtime = new MissionRuntime(m, Loadout.FromCampaign(new CampaignState(campaign)));
            var input = new InputState { CollectiveUp = true, Forward = true };
            for (int i = 0; i < 45; i++)
                runtime.Tick(1f / 30f, input);
            runtime.PrepareRender();
        }

        var state = new CampaignState(campaign);
        state.CompleteMission(campaign.StartMission, 1000, 200);
        var tmp = Path.Combine(Path.GetTempPath(), "voxelcopter-selftest-save.json");
        SaveSystem.Save(state, tmp);
        var loaded = SaveSystem.LoadOrNew(campaign, tmp);
        if (!loaded.IsCompleted(campaign.StartMission))
            throw new InvalidOperationException("Save/load failed.");

        Console.WriteLine($"Self-test OK: {missions.Count} missions, campaign '{campaign.Title}'.");
        return 0;
    }
}
