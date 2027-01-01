using Xunit;

namespace KcdNeuralEdition.UiTests;

public class GuiSmokeTests
{
    [Fact]
    public void GUI001_Launch_ShowsDashboard_DetectsGameAndRealGpu()
    {
        using var env = new UiTestEnvironment();
        if (!env.CanRun)
        {
            return; // published EXE or cached official archive not available on this machine
        }
        env.WriteSettings();
        using var session = env.Launch();
        var game = Ui.WaitForText(session.Main, "GameValue", s => s.Contains("Kingdom Come: Deliverance", StringComparison.OrdinalIgnoreCase));
        var gpu = Ui.WaitForText(session.Main, "GpuValue", s => s.Length > 3 && s != "Unknown", 20000);
        Assert.Contains("NVIDIA", gpu, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("RTX 3070", gpu, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Kingdom Come", game, StringComparison.OrdinalIgnoreCase);
        var recommended = Ui.WaitForText(session.Main, "RecommendedValue", s => s.Length > 3 && s != "-");
        Assert.Contains("Quality", recommended, StringComparison.OrdinalIgnoreCase);
        var version = Ui.Text(session.Main, "VersionText");
        var expectedVersion = UiTestEnvironment.ProjectVersion;
        Assert.Contains(expectedVersion, version);
        var state = Ui.Text(session.Main, "InstallStateValue");
        Assert.Contains("Not installed", state, StringComparison.OrdinalIgnoreCase);
    }
}
