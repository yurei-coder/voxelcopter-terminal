using VoxelCopter.Campaign;
using VoxelCopter.Missions;

namespace VoxelCopter.Tests;

public class CampaignTests
{
    private static CampaignDef Def => MissionLoader.LoadCampaign(ContentPaths.FindContentRoot());

    [Fact]
    public void StartMission_IsUnlocked()
    {
        var state = new CampaignState(Def);
        Assert.True(state.IsUnlocked(Def.StartMission));
        Assert.False(state.IsUnlocked("06-iron-ridge"));
    }

    [Fact]
    public void CompletingMission_UnlocksNeighboursAndPaysCredits()
    {
        var state = new CampaignState(Def);
        state.CompleteMission("01-shakedown", 800, 220);
        Assert.True(state.IsCompleted("01-shakedown"));
        Assert.True(state.IsUnlocked("02-dustoff"));
        Assert.True(state.IsUnlocked("04-overwatch"));
        Assert.True(state.Credits > 0);
        Assert.Equal(800, state.BestScores["01-shakedown"]);
    }

    [Fact]
    public void UpgradePurchase_SpendsCreditsAndRaisesLevel()
    {
        var state = new CampaignState(Def) { Credits = 1000 };
        Assert.True(state.TryBuyUpgrade("armor", out _));
        Assert.Equal(1, state.UpgradeLevel("armor"));
        Assert.True(state.Credits < 1000);
        var loadout = Loadout.FromCampaign(state);
        Assert.True(loadout.MaxArmor > 100f);
    }

    [Fact]
    public void UpgradePurchase_FailsWithoutCredits()
    {
        var state = new CampaignState(Def) { Credits = 0 };
        Assert.False(state.TryBuyUpgrade("engine", out var err));
        Assert.Contains("credits", err, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SaveRoundTrip_PreservesProgress()
    {
        var path = Path.Combine(Path.GetTempPath(), $"voxelcopter-test-{Guid.NewGuid():N}.json");
        try
        {
            var state = new CampaignState(Def);
            state.CompleteMission("01-shakedown", 500, 220);
            state.Credits = 333;
            SaveSystem.Save(state, path);
            var loaded = SaveSystem.LoadOrNew(Def, path);
            Assert.True(loaded.IsCompleted("01-shakedown"));
            Assert.True(loaded.IsUnlocked("02-dustoff"));
            Assert.Equal(333, loaded.Credits);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
