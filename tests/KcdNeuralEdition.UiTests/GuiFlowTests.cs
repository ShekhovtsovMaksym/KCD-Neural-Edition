using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;
using FlaUI.Core.AutomationElements;
using Xunit;

namespace KcdNeuralEdition.UiTests;

public class GuiFlowTests
{
    private static string WaitManifest(UiTestEnvironment env, int timeoutMs = 15000)
    {
        var sw = Stopwatch.StartNew();
        var installs = Path.Combine(env.DataDir, "installs");
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            if (Directory.Exists(installs))
            {
                var file = Directory.EnumerateFiles(installs, "install-manifest.json", SearchOption.AllDirectories).FirstOrDefault();
                if (file is not null)
                {
                    return file;
                }
            }
            Thread.Sleep(150);
        }
        throw new TimeoutException("install-manifest.json was not created.");
    }

    private static void ConfirmInstallAndWaitSuccess(AppSession session, string yesId, string stateContains)
    {
        var yes = Ui.WaitForAnyWindowElement(session, yesId, 20000);
        Ui.Invoke(yes);
        Ui.DismissMessageBox(session, 60000);
        Ui.WaitForText(session.Main, "InstallStateValue", s => s.Contains(stateContains, StringComparison.OrdinalIgnoreCase), 20000);
    }

    [Fact]
    public void GUI_QuickInstall_Lifecycle_Repair_Diagnostics_Uninstall_Reopen()
    {
        using var env = new UiTestEnvironment();
        if (!env.CanRun) return;
        env.WriteSettings();
        var iniPath = Path.Combine(env.BinDir, "KCDDLSS.ini");
        const string userIni = "; user's own config\r\nMode = Performance\r\nUserKey = keepme\r\n";
        File.WriteAllText(iniPath, userIni);

        using (var session = env.Launch())
        {
            Ui.WaitForText(session.Main, "GameValue", s => s.Contains("Kingdom Come: Deliverance", StringComparison.OrdinalIgnoreCase));
            Ui.WaitForText(session.Main, "GpuValue", s => s.Contains("RTX 3070", StringComparison.OrdinalIgnoreCase), 20000);
            Ui.WaitForText(session.Main, "RecommendedValue", s => s.Contains("Quality", StringComparison.OrdinalIgnoreCase));
            Ui.WaitUntil(() => Ui.WaitForId(session.Main, "QuickInstallButton").IsEnabled, 10000);

            // GUI-006 / GUI-009 / GUI-010 / GUI-012: quick install with confirmation and progress.
            Ui.InvokeWhenEnabled(session, "QuickInstallButton");
            var yes = Ui.WaitForAnyWindowElement(session, "ConfirmInstallYes", 20000);
            Ui.Invoke(yes);
            Ui.DismissMessageBox(session, 60000);
            Ui.WaitForText(session.Main, "InstallStateValue", s => s.Contains("Installed", StringComparison.OrdinalIgnoreCase), 20000);

            Assert.True(File.Exists(Path.Combine(env.BinDir, "KCDDLSS.asi")));
            Assert.True(File.Exists(Path.Combine(env.BinDir, "nvngx_dlss.dll")));
            Assert.True(File.Exists(Path.Combine(env.BinDir, "version.dll")));
            Assert.False(Directory.Exists(Path.Combine(env.BinDir, "FrameGeneration")));
            var ini = File.ReadAllText(iniPath);
            Assert.Contains("Mode = Quality", ini);
            Assert.Contains("FrameGeneration = 0", ini);
            Assert.Contains("UserKey = keepme", ini); // user keys preserved
            var manifestFile = WaitManifest(env);
            using (var doc = JsonDocument.Parse(File.ReadAllText(manifestFile)))
            {
                Assert.Equal("nvidia-quality", doc.RootElement.GetProperty("activeProfileKey").GetString());
                Assert.Equal("Nvidia", doc.RootElement.GetProperty("backend").GetString());
            }
        }

        // GUI-020: relaunch with the same data directory; state persists.
        File.WriteAllText(Path.Combine(env.BinDir, "nvngx_dlss.dll"), "TAMPERED");
        using (var session = env.Launch())
        {
            Ui.WaitForText(session.Main, "InstallStateValue", s => s.Contains("Installed", StringComparison.OrdinalIgnoreCase), 20000);
            Ui.WaitForText(session.Main, "ActiveProfileValue", s => s.Contains("Quality", StringComparison.OrdinalIgnoreCase), 15000);

            // GUI-014: repair restores the tampered file.
            Ui.InvokeById(session.Main, "DashboardRepairButton");
            Ui.DismissMessageBox(session, 60000);
            Ui.WaitForText(session.Main, "InstallStateValue", s => s.Contains("Installed", StringComparison.OrdinalIgnoreCase), 20000);
            Assert.True(new FileInfo(Path.Combine(env.BinDir, "nvngx_dlss.dll")).Length > 50_000_000);

            // GUI-017: diagnostics page runs automatically and reports a clean static state (runtime is just "not tested").
            Ui.ClickNav(session, "NavDiagnostics");
            Ui.WaitForId(session.Main, "DiagnosticsReportHeading", 30000);
            var summary = Ui.WaitForText(session.Main, "DiagnosticsSummary", s => s.Contains("No issues", StringComparison.OrdinalIgnoreCase) || s.Contains("issue", StringComparison.OrdinalIgnoreCase), 20000);
            Assert.Contains("No issues", summary, StringComparison.OrdinalIgnoreCase);

            // GUI-021: settings persist across navigation/reload.
            Ui.ClickNav(session, "NavSettings");
            Ui.WaitForId(session.Main, "OfflineModeCheckBox");
            Ui.SetCheckBox(Ui.WaitForId(session.Main, "OfflineModeCheckBox"), true);
            Ui.InvokeById(session.Main, "SettingsSaveButton");
            Ui.WaitForText(session.Main, "SettingsMessage", s => s.Length > 0);
            Assert.Contains("\"offlineMode\": true", File.ReadAllText(env.SettingsPath));
            Ui.ClickNav(session, "NavDashboard");
            Ui.ClickNav(session, "NavSettings");
            Ui.WaitForId(session.Main, "OfflineModeCheckBox");
            Assert.True(Ui.WaitForId(session.Main, "OfflineModeCheckBox").AsCheckBox().IsChecked == true);
            // Switch back to online for the rest of the lifecycle.
            Ui.SetCheckBox(Ui.WaitForId(session.Main, "OfflineModeCheckBox"), false);
            Ui.InvokeById(session.Main, "SettingsSaveButton");

            // GUI-015: uninstall from dashboard with confirmation restores the original user file.
            Ui.ClickNav(session, "NavDashboard");
            Ui.InvokeById(session.Main, "DashboardUninstallButton");
            var uninstallYes = Ui.WaitForAnyWindowElement(session, "ConfirmUninstallYes", 20000);
            Ui.Invoke(uninstallYes);
            Ui.DismissMessageBox(session, 30000);
            Ui.WaitForText(session.Main, "InstallStateValue", s => s.Contains("Not installed", StringComparison.OrdinalIgnoreCase), 20000);
            Assert.False(File.Exists(Path.Combine(env.BinDir, "KCDDLSS.asi")));
            Assert.False(File.Exists(Path.Combine(env.BinDir, "nvngx_dlss.dll")));
            Assert.Equal(userIni, File.ReadAllText(iniPath));
            Assert.False(Directory.EnumerateFiles(Path.Combine(env.DataDir, "installs"), "install-manifest.json", SearchOption.AllDirectories).Any());
        }
    }

    [Fact]
    public void GUI_RestoreBackup_Button_RestoresSnapshotAndRemovesIntegration()
    {
        using var env = new UiTestEnvironment();
        if (!env.CanRun) return;
        env.WriteSettings();
        var iniPath = Path.Combine(env.BinDir, "KCDDLSS.ini");
        const string userIni = "; original\r\nMode = Performance\r\n";
        File.WriteAllText(iniPath, userIni);
        using var session = env.Launch();
        Ui.InvokeWhenEnabled(session, "QuickInstallButton");
        Ui.Invoke(Ui.WaitForAnyWindowElement(session, "ConfirmInstallYes", 20000));
        Ui.DismissMessageBox(session, 60000);
        Ui.WaitForText(session.Main, "InstallStateValue", s => s.Contains("Installed", StringComparison.OrdinalIgnoreCase), 20000);
        Assert.True(File.Exists(Path.Combine(env.BinDir, "nvngx_dlss.dll")));

        Ui.ClickNav(session, "NavBackup");
        Ui.WaitForId(session.Main, "RestoreBackupButton", 15000);
        Ui.InvokeById(session.Main, "RestoreBackupButton");
        var yes = Ui.WaitForAnyWindowElement(session, "ConfirmRestoreYes", 20000);
        Ui.Invoke(yes);
        Ui.DismissMessageBox(session, 60000);
        Ui.WaitForText(session.Main, "BackupMessage", s => s.Contains("Restored", StringComparison.OrdinalIgnoreCase), 20000);
        Assert.Equal(userIni, File.ReadAllText(iniPath));
        Assert.False(File.Exists(Path.Combine(env.BinDir, "nvngx_dlss.dll")));
        Assert.False(File.Exists(Path.Combine(env.BinDir, "KCDDLSS.asi")));
        Ui.ClickNav(session, "NavDashboard");
        Ui.WaitForText(session.Main, "InstallStateValue", s => s.Contains("Not installed", StringComparison.OrdinalIgnoreCase), 20000);
    }

    [Fact]
    public void GUI_CustomWizard_SelectsCustomProfile_InstallsWithCustomSettings()
    {
        using var env = new UiTestEnvironment();
        if (!env.CanRun) return;
        env.WriteSettings();
        using var session = env.Launch();
        Ui.ClickNav(session, "NavInstall");
        Ui.WaitForId(session.Main, "NextButton", 20000);
        Ui.InvokeById(session.Main, "NextButton"); // welcome -> game
        var gameLine = Ui.WaitForText(session.Main, "WizardGameLine", s => s.Contains("KingdomComeDeliverance", StringComparison.OrdinalIgnoreCase), 10000);
        Assert.Contains("KingdomComeDeliverance", gameLine, StringComparison.OrdinalIgnoreCase);
        Ui.InvokeById(session.Main, "NextButton"); // game -> hardware
        var hw = Ui.WaitForText(session.Main, "WizardHardwareLine", s => s.Contains("RTX 3070", StringComparison.OrdinalIgnoreCase), 15000);
        Assert.Contains("RTX 3070", hw, StringComparison.OrdinalIgnoreCase);
        Ui.InvokeById(session.Main, "NextButton"); // hardware -> recommended
        var combo = Ui.WaitForId(session.Main, "ProfileComboBox");
        Ui.SelectComboItem(session, combo, "NVIDIA-07");
        Ui.WaitForId(session.Main, "CustomMode", 10000);
        Ui.SelectComboItem(session, Ui.WaitForId(session.Main, "CustomMode"), "DLAA");
        Ui.SelectComboItem(session, Ui.WaitForId(session.Main, "CustomPreset"), "CNN");
        Ui.SetText(Ui.WaitForId(session.Main, "CustomSharpness"), "0.3");

        Ui.InvokeById(session.Main, "NextButton"); // recommended -> components
        Ui.WaitForId(session.Main, "WizardComponentsList");
        Ui.InvokeById(session.Main, "NextButton"); // components -> license
        Ui.WaitForId(session.Main, "AcceptLicenseCheckBox", 15000);
        Assert.False(Ui.WaitForId(session.Main, "NextButton").IsEnabled);
        Ui.SetCheckBox(Ui.WaitForId(session.Main, "AcceptLicenseCheckBox"), true);
        Ui.WaitUntil(() => Ui.WaitForId(session.Main, "NextButton").IsEnabled, 5000);
        Ui.InvokeById(session.Main, "NextButton"); // license -> summary
        Ui.WaitForId(session.Main, "StartInstallButton", 10000);
        Ui.InvokeById(session.Main, "StartInstallButton");
        var yes = Ui.WaitForAnyWindowElement(session, "ConfirmWizardInstallYes", 20000);
        Ui.Invoke(yes);
        Ui.WaitForId(session.Main, "FinishButton", 60000);
        var message = Ui.Text(session.Main, "InstallMessage");
        Assert.DoesNotContain("did not complete", message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Installation complete", message, StringComparison.OrdinalIgnoreCase);
        Ui.InvokeById(session.Main, "FinishButton");
        Ui.WaitForText(session.Main, "InstallStateValue", s => s.Contains("Installed", StringComparison.OrdinalIgnoreCase), 20000);

        var manifestFile = WaitManifest(env);
        using (var doc = JsonDocument.Parse(File.ReadAllText(manifestFile)))
        {
            Assert.Equal("nvidia-custom", doc.RootElement.GetProperty("activeProfileKey").GetString());
        }
        var ini = File.ReadAllText(Path.Combine(env.BinDir, "KCDDLSS.ini"));
        Assert.Contains("Mode = DLAA", ini);
        Assert.Contains("Preset = CNN", ini);
        Assert.Contains("Sharpness = 0.3", ini);
        Assert.Contains("FrameGeneration = 0", ini);
    }

    [Fact]
    public void GUI_Settings_ManualPathValidation_Persist_LanguageSwitch()
    {
        using var env = new UiTestEnvironment();
        if (!env.CanRun) return;
        env.WriteSettings();
        using var session = env.Launch();
        Ui.ClickNav(session, "NavSettings");
        var pathBox = Ui.WaitForId(session.Main, "GamePathBox", 15000);

        // GUI-004: manual path entry is persisted when the folder exists.
        Ui.SetText(pathBox, env.AltGameRoot);
        Ui.InvokeById(session.Main, "SettingsSaveButton");
        Ui.WaitForText(session.Main, "SettingsMessage", s => s.Length > 0);
        Assert.Contains("gamePath", File.ReadAllText(env.SettingsPath));
        Assert.Contains("steam-alt", File.ReadAllText(env.SettingsPath));

        // GUI-005: an invalid folder is not persisted as the game path.
        Ui.SetText(Ui.WaitForId(session.Main, "GamePathBox"), Path.Combine(env.BaseDir, "does-not-exist-kcd"));
        Ui.InvokeById(session.Main, "SettingsSaveButton");
        Thread.Sleep(300);
        var saved = File.ReadAllText(env.SettingsPath);
        Assert.DoesNotContain("does-not-exist-kcd", saved);
        Assert.Contains("steam-alt", saved);

        // GUI-019: live language switch changes the navigation and UI strings immediately.
        Ui.SelectComboItem(session, Ui.WaitForId(session.Main, "LanguageCombo"), "Русский");
        var navName = Ui.WaitForText(session.Main, "NavDashboard", s => s.Contains("Обзор", StringComparison.OrdinalIgnoreCase), 10000);
        Assert.Contains("Обзор", navName, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"language\": \"ru\"", File.ReadAllText(env.SettingsPath));
        Ui.SelectComboItem(session, Ui.WaitForId(session.Main, "LanguageCombo"), "English");
        Ui.WaitForText(session.Main, "NavDashboard", s => s.Contains("Dashboard", StringComparison.OrdinalIgnoreCase), 10000);
    }

    [Fact]
    public void GUI_PreflightMissingNeuralWeights_OffersChoices_CancelInstall_AndCloseDuringOperation()
    {
        using var env = new UiTestEnvironment();
        if (!env.CanRun) return;
        env.WriteSettings();
        using var session = env.Launch(gpuOverride: "amd:0x7550:AMD Radeon RX 9070:16191", displayOverride: "3840x2160");
        Ui.WaitForText(session.Main, "GpuValue", s => s.Contains("RX 9070", StringComparison.OrdinalIgnoreCase), 20000);
        Ui.WaitForText(session.Main, "RecommendedValue", s => s.Contains("Quality", StringComparison.OrdinalIgnoreCase));

        // GUI-023: missing model weights are reported before installation; Cancel leaves everything untouched.
        Ui.InvokeWhenEnabled(session, "QuickInstallButton");
        Ui.WaitForAnyWindowElement(session, "NeuralChoiceCancel", 15000);
        Assert.NotNull(Ui.WaitForAnyWindowElement(session, "NeuralChoiceFsrOnly", 5000));
        Assert.NotNull(Ui.WaitForAnyWindowElement(session, "NeuralChoiceImport", 5000));
        Ui.Invoke(Ui.WaitForAnyWindowElement(session, "NeuralChoiceCancel", 5000));
        Thread.Sleep(500);
        Ui.WaitForText(session.Main, "InstallStateValue", s => s.Contains("Not installed", StringComparison.OrdinalIgnoreCase));
        AssertNoIntegration(env);

        // GUI-011: choosing "Install FSR Only" and cancelling during the download rolls back / leaves no integration.
        Ui.InvokeWhenEnabled(session, "QuickInstallButton");
        Ui.Invoke(Ui.WaitForAnyWindowElement(session, "NeuralChoiceFsrOnly", 15000));
        Ui.Invoke(Ui.WaitForAnyWindowElement(session, "ConfirmInstallYes", 15000));
        Ui.WaitForId(session.Main, "DashboardCancelButton", 30000);
        Thread.Sleep(400);
        Ui.InvokeById(session.Main, "DashboardCancelButton");
        Ui.WaitUntil(() => !Ui.AnyWindowHasElement(session, "DashboardCancelButton") && !Ui.AnyWindowHasElement(session, "ConfirmInstallYes"), 60000);
        Thread.Sleep(500);
        AssertNoIntegration(env);
        Ui.WaitForText(session.Main, "InstallStateValue", s => s.Contains("Not installed", StringComparison.OrdinalIgnoreCase), 20000);

        // GUI-025: closing the window during an operation asks for confirmation, cancels, waits for rollback and closes.
        Ui.InvokeWhenEnabled(session, "QuickInstallButton");
        Ui.Invoke(Ui.WaitForAnyWindowElement(session, "NeuralChoiceFsrOnly", 15000));
        Ui.Invoke(Ui.WaitForAnyWindowElement(session, "ConfirmInstallYes", 15000));
        Ui.WaitForId(session.Main, "DashboardCancelButton", 30000);
        Thread.Sleep(400);
        var proc = Process.GetProcessById(session.ProcessId);
        // Ask the app to close while the operation is running (WM_CLOSE -> OnClosing).
        session.Main.Close();
        var closeAnyway = Ui.WaitForAnyWindowElement(session, "CloseAnywayButton", 15000);
        Ui.Invoke(closeAnyway);
        Ui.WaitUntil(() => !Ui.IsProcessAlive(session.ProcessId), 60000);
        AssertNoIntegration(env);
    }

    [Fact]
    public void GUI_OfflineInstallFailure_ShowsErrorDialog_LeavesGameUntouched()
    {
        using var env = new UiTestEnvironment(seedCache: false);
        if (!env.CanRun) return;
        env.WriteSettings(offline: true);
        using var session = env.Launch();
        Ui.InvokeWhenEnabled(session, "QuickInstallButton");
        Ui.Invoke(Ui.WaitForAnyWindowElement(session, "ConfirmInstallYes", 20000));
        Ui.DismissMessageBox(session, 30000);
        Ui.WaitForText(session.Main, "InstallStateValue", s => s.Contains("Not installed", StringComparison.OrdinalIgnoreCase));
        AssertNoIntegration(env);
    }

    [Fact]
    public void GUI_GameRunning_BlocksInstallWithMessage()
    {
        using var env = new UiTestEnvironment();
        if (!env.CanRun) return;
        env.WriteSettings();
        var ping = Path.Combine(Environment.SystemDirectory, "ping.exe");
        var fakeGame = Path.Combine(env.BaseDir, "KingdomCome.exe");
        File.Copy(ping, fakeGame, overwrite: true);
        using var dummy = Process.Start(new ProcessStartInfo(fakeGame, "-n 90 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!;
        try
        {
            using var session = env.Launch();
            Ui.InvokeWhenEnabled(session, "QuickInstallButton");
            Ui.Invoke(Ui.WaitForAnyWindowElement(session, "ConfirmInstallYes", 20000));
            Ui.DismissMessageBox(session, 30000);
            Ui.WaitForText(session.Main, "InstallStateValue", s => s.Contains("Not installed", StringComparison.OrdinalIgnoreCase));
            AssertNoIntegration(env);
        }
        finally
        {
            try { if (!dummy.HasExited) dummy.Kill(true); } catch { }
        }
    }

    [Fact]
    public void GUI_ExportDiagnostics_CreatesSanitizedZip()
    {
        using var env = new UiTestEnvironment();
        if (!env.CanRun) return;
        env.WriteSettings();
        using var session = env.Launch();
        Ui.ClickNav(session, "NavDiagnostics");
        Ui.WaitForId(session.Main, "DiagnosticsReportHeading", 30000);
        var zipPath = Path.Combine(env.BaseDir, "exported-diagnostics.zip");
        Ui.InvokeById(session.Main, "ExportDiagnosticsButton");
        // Automate the native Save dialog (#32770) found via Win32 EnumWindows, then drive it through UIA.
        var saveHwnd = Ui.WaitForNativeWindow(session.ProcessId, "#32770", 20000);
        var saveDialog = session.Automation.FromHandle(saveHwnd);
        var edits = saveDialog.FindAllDescendants(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Edit));
        Assert.NotEmpty(edits);
        // The file-name edit is the one with AutomationId 1001 in the common dialog; fallback to the last edit.
        var fileNameEdit = edits.FirstOrDefault(e => e.AutomationId == "1001") ?? edits[^1];
        // Type the full path so the dialog's own change notification fires (ValuePattern alone does not update it).
        fileNameEdit.AsTextBox().Text = "";
        fileNameEdit.Focus();
        Thread.Sleep(150);
        FlaUI.Core.Input.Keyboard.Type(zipPath);
        Thread.Sleep(250);
        Assert.Equal(zipPath, fileNameEdit.AsTextBox().Text);
        FlaUI.Core.Input.Keyboard.Press(FlaUI.Core.WindowsAPI.VirtualKeyShort.ENTER);
        Ui.DismissMessageBox(session, 30000, excludeHandle: saveHwnd);
        Assert.True(File.Exists(zipPath), "Diagnostic ZIP was not written by the GUI export. MessageBox: " + Ui.LastMessageBoxText);
        using var zip = ZipFile.OpenRead(zipPath);
        var names = zip.Entries.Select(e => e.FullName).ToList();
        Assert.Contains("summary.json", names);
        Assert.DoesNotContain(names, n => n.EndsWith(".dll") || n.EndsWith(".asi") || n.EndsWith(".exe") || n.EndsWith(".bin"));
        foreach (var entry in zip.Entries)
        {
            using var reader = new StreamReader(entry.Open());
            var text = reader.ReadToEnd();
            Assert.DoesNotContain(Environment.UserName, text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(Environment.MachineName, text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("kcdne-ui-", text, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static void AssertNoIntegration(UiTestEnvironment env)
    {
        Assert.False(File.Exists(Path.Combine(env.BinDir, "KCDDLSS.asi")));
        Assert.False(File.Exists(Path.Combine(env.BinDir, "KCDDLSS.ini")));
        Assert.False(Directory.Exists(Path.Combine(env.BinDir, "AMDNR")));
        Assert.False(File.Exists(Path.Combine(env.BinDir, "nvngx_dlss.dll")));
        var installs = Path.Combine(env.DataDir, "installs");
        if (Directory.Exists(installs))
        {
            Assert.False(Directory.EnumerateFiles(installs, "install-manifest.json", SearchOption.AllDirectories).Any());
        }
    }
}


