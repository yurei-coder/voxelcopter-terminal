using VoxelCopter.Campaign;
using VoxelCopter.Input;
using VoxelCopter.Missions;
using VoxelCopter.World;

namespace VoxelCopter.Tests;

public class MissionTests
{
    private static string Content => ContentPaths.FindContentRoot();

    [Fact]
    public void LoadsAtLeastSixMissions()
    {
        var missions = MissionLoader.LoadAllMissions(Content);
        Assert.True(missions.Count >= 6);
        Assert.All(missions, m => Assert.False(string.IsNullOrWhiteSpace(m.Name)));
        Assert.Contains(missions, m => m.Objectives.Any(o => o.Type == "destroy"));
        Assert.Contains(missions, m => m.Objectives.Any(o => o.Type == "rescue"));
        Assert.Contains(missions, m => m.Objectives.Any(o => o.Type == "escort"));
        Assert.Contains(missions, m => m.Objectives.Any(o => o.Type == "recon"));
        Assert.Contains(missions, m => m.Objectives.Any(o => o.Type == "defend"));
    }

    [Fact]
    public void CampaignReferencesExistingMissions()
    {
        var campaign = MissionLoader.LoadCampaign(Content);
        var ids = MissionLoader.LoadAllMissions(Content).Select(m => m.Id).ToHashSet();
        Assert.Contains(campaign.StartMission, ids);
        foreach (var node in campaign.Nodes)
        {
            Assert.Contains(node.Id, ids);
            foreach (var next in node.Unlocks)
                Assert.Contains(next, ids);
        }
    }

    [Fact]
    public void DestroyObjective_CompletesWhenTargetsDie()
    {
        var def = MissionLoader.LoadMission(Content, "01-shakedown");
        var runtime = new MissionRuntime(def, new Loadout());
        foreach (var e in runtime.Enemies)
            e.Health = 0;
        runtime.Tick(0.05f, new InputState());
        Assert.Equal(MissionOutcome.Success, runtime.Outcome);
    }

    [Fact]
    public void Rescue_RequiresDeliveryToBase()
    {
        var def = MissionLoader.LoadMission(Content, "02-dustoff");
        var runtime = new MissionRuntime(def, new Loadout());
        Assert.Equal(MissionOutcome.Running, runtime.Outcome);
        foreach (var h in runtime.Hostages)
        {
            runtime.Player.Position = h.Position;
            runtime.Player.Landed = true;
            runtime.Tick(0.05f, new InputState());
        }
        Assert.True(runtime.Player.HostagesAboard > 0 || runtime.Hostages.All(h => h.Rescued));
        Assert.Equal(MissionOutcome.Running, runtime.Outcome);

        runtime.Player.Position = new Entities.Vec3(def.World.BaseX, runtime.StaticWorld.GroundHeight(def.World.BaseX, def.World.BaseZ) + 1.1f, def.World.BaseZ);
        runtime.Player.Landed = true;
        runtime.Tick(0.05f, new InputState());
        Assert.Equal(MissionOutcome.Success, runtime.Outcome);
    }

    [Fact]
    public void Recon_AdvancesWhenFlyingThroughBeacon()
    {
        var def = MissionLoader.LoadMission(Content, "04-overwatch");
        var runtime = new MissionRuntime(def, new Loadout());
        var wp = def.Objectives[0].Waypoints![0];
        runtime.Player.Landed = false;
        runtime.Player.Position = new Entities.Vec3(wp.X, 18, wp.Z);
        runtime.Tick(0.05f, new InputState { CollectiveUp = true });
        Assert.True(runtime.WaypointIndex >= 1);
    }

    [Fact]
    public void InvalidMission_Throws()
    {
        var bad = new MissionDef { Id = "bad", World = new WorldDef { SizeX = 8, SizeZ = 8 } };
        Assert.Throws<InvalidDataException>(() => MissionLoader.Validate(bad));
    }
}
