using KcdNeuralEdition.Core.Models;

namespace KcdNeuralEdition.Diagnostics;

/// <summary>Combines log evidence with the expected profile and produces an honest runtime verification state.</summary>
public static class RunAnalyzer
{
    public static RunAnalysis Analyze(ProfileDefinition? expectedProfile, KcddlssLogAnalysis kcddlss, AmdnrLogAnalysis? amdnr, int displayWidth = 0, int displayHeight = 0,
        DateTimeOffset? installUpdatedUtc = null, DateTimeOffset? logTimestampUtc = null)
    {
        var run = new RunAnalysis
        {
            ExpectedProfileKey = expectedProfile?.Key,
            Kcddlss = kcddlss,
            Amdnr = amdnr,
            InstallUpdatedUtc = installUpdatedUtc,
            LogLastWriteUtc = logTimestampUtc,
        };

        if (!kcddlss.LogPresent)
        {
            run.State = RunState.NotTested;
            run.Verification = VerificationStatus.NotTested;
            run.Summary = "No KCDDLSS.log found. Launch the game once after installation.";
            return run;
        }

        // A log written before the most recent installation/reconfiguration cannot prove the new state.
        // Keep a 2-second tolerance for file-system timestamp granularity.
        if (installUpdatedUtc is not null && logTimestampUtc is not null && logTimestampUtc.Value < installUpdatedUtc.Value.AddSeconds(-2))
        {
            run.StaleLogDetected = true;
            run.State = RunState.NotTested;
            run.Verification = VerificationStatus.NotTested;
            run.Summary = $"KCDDLSS.log was last written at {logTimestampUtc.Value.UtcDateTime:yyyy-MM-dd HH:mm:ss} UTC, before the current installation/configuration ({installUpdatedUtc.Value.UtcDateTime:yyyy-MM-dd HH:mm:ss} UTC). Launch the game once after installing to verify at runtime.";
            return run;
        }

        var backend = expectedProfile?.Backend ?? GraphicsBackend.None;
        run.ActiveBackend = kcddlss.IsNvidiaDriverNgx ? "NVIDIA DLSS (driver NGX)"
            : kcddlss.IsAmdnrProvider ? "AMDNR (AMD NR / OptiScaler NGX provider)"
            : kcddlss.NgxProviderFromIni ? $"Third-party NGX provider: {kcddlss.NgxProviderPath}"
            : "Unknown / not initialised";

        if (kcddlss.FallbackDetected || kcddlss.ErrorLines.Count > 0)
        {
            run.FallbackDetected = kcddlss.FallbackDetected || kcddlss.ErrorLines.Any(e => e.Contains("no NGX", StringComparison.OrdinalIgnoreCase) || e.Contains("fallback", StringComparison.OrdinalIgnoreCase));
            if (run.FallbackDetected)
            {
                run.FallbackReasons.AddRange(kcddlss.FallbackReasons);
            }
        }

        if (expectedProfile is null)
        {
            run.State = kcddlss.FeatureCreated ? RunState.RuntimeVerified : RunState.PartiallyWorking;
            run.Verification = kcddlss.FeatureCreated ? VerificationStatus.RuntimeVerified : VerificationStatus.Installed;
            run.Summary = "No active profile expectation; log shows " + (kcddlss.FeatureCreated ? "an active upscaler" : "no active upscaler") + ".";
            return run;
        }

        if (backend == GraphicsBackend.Nvidia)
        {
            AnalyzeNvidia(run, expectedProfile, kcddlss, displayWidth, displayHeight);
        }
        else if (backend == GraphicsBackend.Amd)
        {
            AnalyzeAmd(run, expectedProfile, kcddlss, amdnr ?? new AmdnrLogAnalysis());
        }
        else
        {
            run.State = RunState.NotTested;
            run.Summary = "No backend expectation.";
        }

        Finalize(run);
        return run;
    }

    private static void AnalyzeNvidia(RunAnalysis run, ProfileDefinition profile, KcddlssLogAnalysis log, int displayWidth, int displayHeight)
    {
        if (log.IsAmdProvider)
        {
            run.FallbackDetected = true;
            run.FallbackReasons.Add($"NVIDIA profile expected native driver NGX, but KCDDLSS.ini forced NgxDll = {log.NgxProviderPath}");
            run.CriteriaFailed.Add("No forced AMD/third-party NGX provider (NgxDll)");
            return;
        }
        if (!log.IsNvidiaDriverNgx)
        {
            run.CriteriaFailed.Add("NVIDIA NGX initialised from the driver (NVSDK_NGX_D3D11_Init_ProjectID result 0x1)");
            if (!string.IsNullOrEmpty(log.AdapterVendorId) && log.AdapterVendorId != "0x10de")
            {
                run.FallbackDetected = true;
                run.FallbackReasons.Add($"Adapter vendor {log.AdapterVendorId} is not NVIDIA");
            }
            return;
        }

        run.UpscalerInitialized = true;
        run.ExpectedBackendConfirmed = true;
        run.CriteriaMet.Add("NVIDIA driver NGX initialised (result 0x1), no NgxDll override");
        if (log.AdapterVendorId == "0x10de")
        {
            run.CriteriaMet.Add($"NVIDIA adapter: {log.AdapterName} ({log.AdapterVendorId}:{log.AdapterDeviceId}, {log.AdapterVramMb} MB)");
        }

        var expectedMode = profile.Kcddlss.TryGetValue("Mode", out var m) ? m : "Quality";
        var expectedPreset = profile.Kcddlss.TryGetValue("Preset", out var p) ? p : "Transformer";

        if (!log.FeatureCreated)
        {
            run.CriteriaFailed.Add($"CreateFeature succeeded (last result: {log.FeatureResult ?? "none"})");
            return;
        }
        run.UpscalingActive = true;
        run.CriteriaMet.Add($"DLSS feature created: {log.RenderWidth}x{log.RenderHeight} -> {log.OutputWidth}x{log.OutputHeight} {log.FeatureMode}");

        if (string.Equals(log.AppliedMode, expectedMode, StringComparison.OrdinalIgnoreCase) || string.Equals(log.FeatureMode, expectedMode, StringComparison.OrdinalIgnoreCase))
        {
            run.CriteriaMet.Add($"Mode = {expectedMode}");
        }
        else
        {
            run.CriteriaFailed.Add($"Mode: expected {expectedMode}, log shows {log.AppliedMode ?? log.FeatureMode ?? "unknown"}");
        }

        var expectedLetter = ExpectedPresetLetter(expectedPreset, expectedMode);
        if (string.Equals(log.RenderPresetKind, expectedPreset, StringComparison.OrdinalIgnoreCase))
        {
            run.CriteriaMet.Add($"Model preset: {log.RenderPresetKind} -> {log.RenderPresetLetter}");
            if (expectedLetter is not null && !string.Equals(log.RenderPresetLetter, expectedLetter, StringComparison.OrdinalIgnoreCase))
            {
                run.CriteriaFailed.Add($"Preset letter for {expectedPreset}/{expectedMode} on RTX 30 should be {expectedLetter}, log shows {log.RenderPresetLetter}");
            }
        }
        else
        {
            run.CriteriaFailed.Add($"Model preset: expected {expectedPreset}, log shows {log.RenderPresetKind ?? "unknown"}");
        }

        if (displayWidth > 0 && displayHeight > 0)
        {
            var expectedRes = ResolutionCalculator.Calculate(displayWidth, displayHeight, ResolutionCalculator.ParseMode(expectedMode));
            if (log.OutputWidth == displayWidth && log.OutputHeight == displayHeight &&
                log.RenderWidth == expectedRes.RenderWidth && log.RenderHeight == expectedRes.RenderHeight)
            {
                run.CriteriaMet.Add($"Resolution verified: {log.RenderWidth}x{log.RenderHeight} -> {log.OutputWidth}x{log.OutputHeight} on {displayWidth}x{displayHeight} display");
            }
            else
            {
                run.CriteriaFailed.Add($"Resolution: expected {expectedRes.RenderWidth}x{expectedRes.RenderHeight} -> {displayWidth}x{displayHeight}, log shows {log.RenderWidth}x{log.RenderHeight} -> {log.OutputWidth}x{log.OutputHeight}");
            }
        }
        else if (log.RenderWidth is > 0 && log.OutputWidth is > 0)
        {
            run.CriteriaMet.Add($"Resolution: {log.RenderWidth}x{log.RenderHeight} -> {log.OutputWidth}x{log.OutputHeight}");
        }

        if (log.FrameGenerationActivitySeen)
        {
            run.FrameGenerationActive = true;
            run.CriteriaFailed.Add("Frame Generation is active but must be OFF");
        }
        else
        {
            run.CriteriaMet.Add("Frame Generation OFF (no frame generation activity in log)");
        }

        if (log.Errors is > 0)
        {
            run.CriteriaFailed.Add($"KCDDLSS reported {log.Errors} errors");
        }
        else if (log.FramesUpscaled is > 0)
        {
            run.CriteriaMet.Add($"{log.FramesUpscaled} frames upscaled, 0 errors");
        }
        else if (log.FirstFrameCopied)
        {
            run.CriteriaMet.Add("First upscaled frame evaluated and copied");
        }
    }

    private static string? ExpectedPresetLetter(string preset, string mode)
    {
        if (string.Equals(preset, "Transformer", StringComparison.OrdinalIgnoreCase)) return "K"; // RTX 20/30 always K
        if (!string.Equals(preset, "CNN", StringComparison.OrdinalIgnoreCase)) return null;
        return mode.ToLowerInvariant() switch
        {
            "performance" or "balanced" or "quality" => "E",
            "ultraperformance" or "ultraquality" or "dlaa" => "F",
            _ => null,
        };
    }

    private static void AnalyzeAmd(RunAnalysis run, ProfileDefinition profile, KcddlssLogAnalysis log, AmdnrLogAnalysis amd)
    {
        if (!log.IsAmdnrProvider)
        {
            run.FallbackDetected = true;
            run.FallbackReasons.Add(log.IsNvidiaDriverNgx
                ? "AMD profile expected AMDNR via NgxDll, but KCDDLSS used the NVIDIA driver NGX"
                : $"AMDNR provider was not loaded (Ngx source: {log.NgxProviderPath ?? "none"})");
            run.CriteriaFailed.Add("AMDNR\\OptiScaler.dll loaded as NGX provider through NgxDll");
            return;
        }
        run.UpscalerInitialized = true;
        run.ExpectedBackendConfirmed = true;
        run.CriteriaMet.Add("NGX provider from KCDDLSS.ini NgxDll: AMDNR\\OptiScaler.dll");

        if (!log.FeatureCreated)
        {
            run.CriteriaFailed.Add("KCDDLSS CreateFeature did not succeed");
            return;
        }
        run.UpscalingActive = true;
        run.CriteriaMet.Add($"KCDDLSS CreateFeature {log.RenderWidth}x{log.RenderHeight} -> {log.OutputWidth}x{log.OutputHeight} {log.FeatureMode} result 0x1");

        if (amd.FsrVersion is not null)
        {
            if (amd.FsrVersion.StartsWith("4.1.2", StringComparison.Ordinal)) run.CriteriaMet.Add($"FSR upscaler in use: '{amd.FsrVersion}'");
            else run.CriteriaFailed.Add($"FSR version: expected 4.1.2, log shows {amd.FsrVersion}");
        }
        else
        {
            run.CriteriaFailed.Add("FSR upscaler version line not found in OptiScaler.log");
        }
        if (amd.FsrLoadedFromLegacyFolder)
        {
            run.CriteriaFailed.Add("FSR loaded from legacy Bin\\Win64\\OptiScaler folder instead of AMDNR\\OptiScaler ([Libraries] OptiDllPath)");
        }
        else if (amd.FsrLoadedFromAmdnrFolder)
        {
            run.CriteriaMet.Add("FSR loaded from AMDNR\\OptiScaler");
        }

        var expectNr = profile.RequiresNeuralModel;
        if (!expectNr)
        {
            if (amd.PipelineRuntime is "mochi009" || amd.MochiGpuMsAvg is not null)
            {
                run.CriteriaFailed.Add("Neural Rendering is running but the profile requires it OFF");
            }
            else
            {
                run.CriteriaMet.Add("Neural Rendering OFF");
            }
        }
        else
        {
            if (amd.MochiRuntimeLoaded)
            {
                run.CriteriaMet.Add($"Mochi runtime loaded: version {amd.MochiRuntimeVersion} (C-ABI)");
            }
            else
            {
                run.CriteriaFailed.Add("Mochi runtime load line not found");
            }
            if (amd.PipelineRuntime == "mochi009")
            {
                run.CriteriaMet.Add($"Pipeline runtime: {amd.PipelineRuntime}");
                if (amd.MochiModel is not null) run.CriteriaMet.Add($"Model: {amd.MochiModel} ({amd.MochiNetworkSize})");
                if (amd.MochiGpuMsAvg is not null)
                {
                    run.NeuralRenderingActive = true;
                    run.NeuralGpuTimeMs = amd.MochiGpuMsAvg.Value;
                    run.CriteriaMet.Add($"Mochi GPU avg {amd.MochiGpuMsAvg:0.00} ms (frames {amd.MochiTimingFirstFrame}-{amd.MochiTimingLastFrame}, network {amd.MochiNetworkSize})");
                }
                else
                {
                    run.CriteriaFailed.Add("Mochi timing line not found yet");
                }
                if (amd.NrFirstOutput is not null) run.CriteriaMet.Add($"NR first output: {amd.NrFirstOutput}");

                var expectedPlacement = profile.Amdnr.TryGetValue("DlssNr.AmdPlacement", out var pl) ? pl : "pre";
                // AMDNR configuration uses pre/post; its pipeline snapshot logs place=before/after (or post).
                var expectedLogPlacement = expectedPlacement.Equals("pre", StringComparison.OrdinalIgnoreCase) ? "before" : "post";
                var placementMatches = amd.PipelinePlacement is not null &&
                                       (string.Equals(amd.PipelinePlacement, expectedLogPlacement, StringComparison.OrdinalIgnoreCase) ||
                                        (expectedLogPlacement == "post" && amd.PipelinePlacement.Equals("after", StringComparison.OrdinalIgnoreCase)));
                if (placementMatches)
                {
                    run.CriteriaMet.Add($"Neural placement: {(expectedPlacement == "pre" ? "Before Upscaling" : "After Upscaling")}");
                }
                else
                {
                    run.CriteriaFailed.Add($"Neural placement: expected {(expectedPlacement == "pre" ? "before" : "post")}, log shows {amd.PipelinePlacement ?? "unknown"}");
                }
                var expectFoveated = profile.Amdnr.TryGetValue("DlssNr.AmdFoveatedNr", out var fv) && string.Equals(fv, "true", StringComparison.OrdinalIgnoreCase);
                if (amd.PipelineFoveated == expectFoveated)
                {
                    run.CriteriaMet.Add(expectFoveated ? "Foveated NR active" : "Foveated NR OFF");
                }
                else
                {
                    run.CriteriaFailed.Add($"Foveated NR: expected {(expectFoveated ? "ON" : "OFF")}");
                }
            }
            else
            {
                run.CriteriaFailed.Add($"Neural Rendering runtime: expected mochi009, log shows {amd.PipelineRuntime ?? "none"}");
            }
        }

        if (!string.Equals(amd.PipelineFg, "none", StringComparison.OrdinalIgnoreCase) && amd.PipelineFg is not null)
        {
            run.FrameGenerationActive = true;
            run.CriteriaFailed.Add($"Frame Generation pipeline state is '{amd.PipelineFg}', expected 'none'");
        }
        else
        {
            run.CriteriaMet.Add("Frame Generation OFF (pipeline fg=none)");
        }
    }

    private static void Finalize(RunAnalysis run)
    {
        if (run.CriteriaFailed.Count == 0 && run.CriteriaMet.Count > 0)
        {
            run.State = RunState.RuntimeVerified;
            run.Verification = VerificationStatus.RuntimeVerified;
            run.Summary = $"Runtime verified: {run.CriteriaMet.Count} criteria confirmed by logs.";
        }
        else if (run.FallbackDetected && !run.UpscalingActive)
        {
            run.State = RunState.Failed;
            run.Verification = VerificationStatus.Failed;
            run.Summary = "Failed: " + string.Join("; ", run.FallbackReasons.Concat(run.CriteriaFailed).Take(3));
        }
        else if (run.UpscalingActive)
        {
            run.State = RunState.PartiallyWorking;
            run.Verification = VerificationStatus.PartiallyWorking;
            run.Summary = $"Partially working: {run.CriteriaFailed.Count} criteria not met ({string.Join("; ", run.CriteriaFailed.Take(3))}).";
        }
        else
        {
            run.State = RunState.PartiallyWorking;
            run.Verification = VerificationStatus.Installed;
            run.Summary = "Log present but upscaling was not confirmed: " + string.Join("; ", run.CriteriaFailed.Take(3));
        }
    }
}
