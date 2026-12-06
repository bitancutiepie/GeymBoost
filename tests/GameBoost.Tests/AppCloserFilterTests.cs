using GameBoost.Core.Models;
using GameBoost.Core.Tweaks;

namespace GameBoost.Tests;

public sealed class AppCloserFilterTests
{
    [Theory]
    [InlineData("vgc")]
    [InlineData("vgtray")]
    [InlineData("BEService")]
    [InlineData("EasyAntiCheat")]
    [InlineData("explorer")]
    [InlineData("dwm")]
    [InlineData("MsMpEng")]
    [InlineData("HwPCCoreService")]
    [InlineData("GameBoost")]
    public void FilterSafeTargets_NeverAllowsHardProtectedProcesses(string protectedName)
    {
        var config = new AppConfig();
        var candidates = new[]
        {
            new RunningAppCandidate { ProcessName = protectedName, IsSelectedToClose = true, RamMb = 500 },
            new RunningAppCandidate { ProcessName = "chrome", IsSelectedToClose = true, RamMb = 1900 }
        };

        var filtered = AppCloserTweak.FilterSafeTargets(candidates, config);

        Assert.Single(filtered);
        Assert.Equal("chrome", filtered[0].ProcessName);
    }

    [Theory]
    [InlineData("vgc")]
    [InlineData("vgk")]
    [InlineData("BEService")]
    [InlineData("EasyAntiCheat_EOS")]
    [InlineData("WinDefend")]
    [InlineData("HwPCCoreService")]
    [InlineData("HWVEAudioService")]
    [InlineData("MBAMainService")]
    [InlineData("IntelAudioService")]
    [InlineData("WlanSvc")]
    public void IsServiceSafeToPause_BlocksAntiCheatSecurityAndHuaweiThermalServices(string serviceName)
    {
        var config = new AppConfig();
        Assert.False(config.IsServiceSafeToPause(serviceName));
    }

    [Theory]
    [InlineData("Discord")]
    [InlineData("Steam")]
    [InlineData("RiotClientServices")]
    [InlineData("RobloxPlayerBeta")]
    [InlineData("VALORANT")]
    [InlineData("cs2")]
    public void DefaultConfig_ProtectsDiscordLaunchersAndCompetitiveGames(string processName)
    {
        var config = new AppConfig();
        Assert.True(config.IsProcessUserProtected(processName));
    }
}
