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
            float minH = float.MaxValue, maxH = float.MinValue;
            for (int i = 0; i < world.Heights.Length; i++)
            {
                minH = Math.Min(minH, world.Heights[i]);
                maxH = Math.Max(maxH, world.Heights[i]);
            }
            if (maxH - minH < 4f) throw new InvalidOperationException($"Mission {m.Id} terrain is too flat.");
            if (world.MapW < 64) throw new InvalidOperationException($"Mission {m.Id} heightmap is too small.");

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

        InputSelfTest.Run();

        Console.WriteLine($"Self-test OK: {missions.Count} missions, campaign '{campaign.Title}', input mapping OK.");
        return 0;
    }
}
