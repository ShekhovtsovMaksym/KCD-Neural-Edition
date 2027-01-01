using System.Globalization;
using System.Text;
using KcdNeuralEdition.Core.Ini;
using KcdNeuralEdition.Core.Models;

namespace KcdNeuralEdition.Core.Configuration;

public static class ConfigGenerator
{
    public const string KcddlssIniFileName = "KCDDLSS.ini";
    public const string AmdnrOptiScalerIniFileName = "OptiScaler.ini";

    /// <summary>Keys KCD Neural Edition manages in KCDDLSS.ini. Everything else in the file is preserved.</summary>
    public static readonly IReadOnlyList<string> ManagedKcddlssKeys =
    [
        "Mode", "Preset", "Sharpness", "FrameGeneration", "MipBiasOffset", "GIFullRes", "InventoryFix",
        "StableBlur", "CleanMotionBlur", "SmoothRipples", "ShowInfo", "NgxDll",
    ];

    /// <summary>Required DLSS settings documented by KCDDLSS; also used to validate custom overrides.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> AllowedValues = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["Mode"] = ["Auto", "DLAA", "UltraQuality", "Quality", "Balanced", "Performance", "UltraPerformance", "Native"],
        ["Preset"] = ["Transformer", "CNN"],
        ["FrameGeneration"] = ["0"],
    };

    public static readonly string[] BooleanKeys = ["GIFullRes", "InventoryFix", "StableBlur", "CleanMotionBlur", "SmoothRipples", "ShowInfo"];

    public static string BuildKcddlssIniText(ProfileDefinition profile, IReadOnlyDictionary<string, string>? overrides = null)
    {
        var settings = EffectiveKcddlssSettings(profile, overrides);
        var sb = new StringBuilder();
        sb.Append("; KCD DLSS settings, read at game start. Delete a line to get its default. More settings: README.txt.\r\n");
        sb.Append("\r\n");
        sb.Append("; DLSS / Upscaling: Auto (chosen for your screen), DLAA, UltraQuality, Quality, Balanced, Performance, UltraPerformance\r\n");
        sb.Append("; or Native (= Off). The rows in the game's Advanced Graphics menu write Mode, Preset, Sharpness and FrameGeneration.\r\n");
        sb.Append("Mode = ").Append(settings["Mode"]).Append("\r\n");
        sb.Append("\r\n");
        sb.Append("; DLSS Model: Transformer (sharper, steadier) or CNN (older, a little faster).\r\n");
        sb.Append("Preset = ").Append(settings["Preset"]).Append("\r\n");
        sb.Append("\r\n");
        sb.Append("; Sharpening, 0 to 1. The menu's steps are 0, 0.3, 0.6 and 0.9.\r\n");
        sb.Append("Sharpness = ").Append(settings["Sharpness"]).Append("\r\n");
        sb.Append("\r\n");
        sb.Append("; Frame generation: disabled by KCD Neural Edition (FrameGeneration = 0).\r\n");
        sb.Append("FrameGeneration = 0\r\n");
        sb.Append("\r\n");
        sb.Append("; Texture detail. NVIDIA and AMD recommend -1.0, Intel 0. Closer to 0 = softer textures, less shimmer.\r\n");
        sb.Append("MipBiasOffset = ").Append(settings["MipBiasOffset"]).Append("\r\n");
        sb.Append("\r\n");
        sb.Append("; 1 = finer global illumination (the game's own looks blocky at DLSS render sizes). 0 = the game's own, a little faster.\r\n");
        sb.Append("GIFullRes = ").Append(settings["GIFullRes"]).Append("\r\n");
        sb.Append("\r\n");
        sb.Append("; 1 = smooth outline of the character in the inventory. 0 = the game's own blocky outline.\r\n");
        sb.Append("InventoryFix = ").Append(settings["InventoryFix"]).Append("\r\n");
        sb.Append("\r\n");
        sb.Append("; 1 = calmer highlights in blurred backgrounds and steadier hair (upstream default). 0 = off.\r\n");
        sb.Append("StableBlur = ").Append(settings["StableBlur"]).Append("\r\n");
        sb.Append("\r\n");
        sb.Append("; 1 = draw the game's motion blur after the upscaler (upstream default). 0 = the game's own.\r\n");
        sb.Append("CleanMotionBlur = ").Append(settings["CleanMotionBlur"]).Append("\r\n");
        sb.Append("\r\n");
        sb.Append("; 1 = water ripples move at the full frame rate (upstream default). 0 = the game's own.\r\n");
        sb.Append("SmoothRipples = ").Append(settings["SmoothRipples"]).Append("\r\n");
        sb.Append("\r\n");
        sb.Append("; 1 = a status line in the corner of the picture: mode, resolutions, frame rate. Console: r_DLSSInfo 1.\r\n");
        sb.Append("ShowInfo = ").Append(settings["ShowInfo"]).Append("\r\n");
        if (settings.TryGetValue("NgxDll", out var ngx) && !string.IsNullOrWhiteSpace(ngx))
        {
            sb.Append("\r\n");
            sb.Append("; AMD backend: load AMDNR's OptiScaler.dll as the NGX provider (single OptiScaler instance).\r\n");
            sb.Append("NgxDll = ").Append(ngx).Append("\r\n");
        }
        return sb.ToString();
    }

    public static IReadOnlyDictionary<string, string> EffectiveKcddlssSettings(ProfileDefinition profile, IReadOnlyDictionary<string, string>? overrides)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in profile.Kcddlss)
        {
            result[kv.Key] = kv.Value;
        }
        if (overrides is not null)
        {
            foreach (var kv in overrides)
            {
                if (!ManagedKcddlssKeys.Contains(kv.Key, StringComparer.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException($"Key '{kv.Key}' is not a managed KCDDLSS setting.");
                }
                result[kv.Key] = kv.Value;
            }
        }
        ValidateKcddlssSettings(result, profile.Backend);
        return result;
    }

    public static void ValidateKcddlssSettings(IReadOnlyDictionary<string, string> settings, GraphicsBackend backend)
    {
        if (!settings.TryGetValue("FrameGeneration", out var fg) || fg != "0")
        {
            throw new InvalidOperationException("FrameGeneration must be 0 (Frame Generation is disabled by policy).");
        }
        if (settings.TryGetValue("Mode", out var mode))
        {
            var allowed = AllowedValues["Mode"];
            if (!allowed.Contains(mode, StringComparer.OrdinalIgnoreCase))
            {
                // Be tolerant of "mode X" style written by KCDDLSS itself.
                var cleaned = mode.Replace("mode", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
                if (!allowed.Contains(cleaned, StringComparer.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException($"Unsupported KCDDLSS Mode '{mode}'.");
                }
                settings = new Dictionary<string, string>(settings, StringComparer.OrdinalIgnoreCase) { ["Mode"] = cleaned };
            }
        }
        if (settings.TryGetValue("Preset", out var preset) && !AllowedValues["Preset"].Contains(preset, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Unsupported KCDDLSS Preset '{preset}'.");
        }
        if (settings.TryGetValue("Sharpness", out var sharp) && (!double.TryParse(sharp, NumberStyles.Float, CultureInfo.InvariantCulture, out var sv) || sv < 0 || sv > 1))
        {
            throw new InvalidOperationException($"Sharpness '{sharp}' must be between 0 and 1.");
        }
        foreach (var key in BooleanKeys)
        {
            if (settings.TryGetValue(key, out var b) && b is not ("0" or "1"))
            {
                throw new InvalidOperationException($"{key} must be 0 or 1.");
            }
        }
        if (settings.TryGetValue("MipBiasOffset", out var mip) && (!double.TryParse(mip, NumberStyles.Float, CultureInfo.InvariantCulture, out var mv) || mv < -4 || mv > 2))
        {
            throw new InvalidOperationException($"MipBiasOffset '{mip}' is out of range.");
        }
        if (settings.TryGetValue("NgxDll", out var ngx) && !string.IsNullOrEmpty(ngx))
        {
            if (backend != GraphicsBackend.Amd)
            {
                throw new InvalidOperationException("NgxDll must not be set for an NVIDIA profile: native NVIDIA DLSS must not be forced onto an AMD NGX provider.");
            }
            if (!ngx.Equals(@"AMDNR\OptiScaler.dll", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Only AMDNR\\OptiScaler.dll is accepted as NgxDll for the AMD backend.");
            }
        }
    }

    /// <summary>Patches an existing KCDDLSS.ini in place, preserving comments, unknown keys and encoding.</summary>
    public static bool ApplyKcddlssSettings(IniDocument doc, ProfileDefinition profile, IReadOnlyDictionary<string, string>? overrides = null)
    {
        var settings = EffectiveKcddlssSettings(profile, overrides);
        var changed = false;
        foreach (var key in ManagedKcddlssKeys)
        {
            if (settings.TryGetValue(key, out var value))
            {
                changed |= doc.Set(key, value).Changed;
            }
            else if (string.Equals(key, "NgxDll", StringComparison.OrdinalIgnoreCase))
            {
                // Never leave an AMD NGX provider forced under an NVIDIA profile.
                var existing = doc.Get("NgxDll");
                if (existing is not null && (profile.Backend == GraphicsBackend.Nvidia || !existing.StartsWith("AMDNR", StringComparison.OrdinalIgnoreCase)))
                {
                    changed |= doc.Remove("NgxDll");
                }
            }
        }
        return changed;
    }

    public static (string Section, string Key) SplitAmdnrKey(string dottedKey)
    {
        var idx = dottedKey.IndexOf('.');
        if (idx <= 0 || idx == dottedKey.Length - 1)
        {
            throw new InvalidOperationException($"AMDNR setting '{dottedKey}' must use 'Section.Key' form.");
        }
        return (dottedKey[..idx], dottedKey[(idx + 1)..]);
    }

    public static IReadOnlyDictionary<string, string> EffectiveAmdnrSettings(ProfileDefinition profile, IReadOnlyDictionary<string, string>? overrides)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in profile.Amdnr)
        {
            result[kv.Key] = kv.Value;
        }
        if (overrides is not null)
        {
            foreach (var kv in overrides)
            {
                if (!profile.Amdnr.ContainsKey(kv.Key))
                {
                    throw new InvalidOperationException($"'{kv.Key}' is not a managed AMDNR setting.");
                }
                result[kv.Key] = kv.Value;
            }
        }
        ValidateAmdnrSettings(result);
        return result;
    }

    /// <summary>Validates the AMDNR settings this project manages. Only documented keys and ranges are accepted;
    /// unknown values are rejected so imported/custom profiles cannot smuggle arbitrary configuration.</summary>
    public static void ValidateAmdnrSettings(IReadOnlyDictionary<string, string> settings)
    {
        if (settings.TryGetValue("FrameGen.Enabled", out var fg) && !string.Equals(fg, "false", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("FrameGen.Enabled must stay false.");
        }
        if (settings.TryGetValue("FrameGen.FGInput", out var fgi) && !string.Equals(fgi, "nofg", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("FrameGen.FGInput must stay nofg.");
        }
        if (settings.TryGetValue("FrameGen.FGOutput", out var fgo) && !string.Equals(fgo, "nofg", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("FrameGen.FGOutput must stay nofg.");
        }
        if (settings.TryGetValue("DlssNr.AmdFinalImage", out var fi) && !string.Equals(fi, "false", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("DlssNr.AmdFinalImage must stay false.");
        }
        if (settings.TryGetValue("Upscalers.Dx11Upscaler", out var dx11) && !string.Equals(dx11, "ffx_12", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Upscalers.Dx11Upscaler must be ffx_12 (FSR 4.1.2 through AMDNR).");
        }
        if (settings.TryGetValue("DlssNr.NrBackend", out var backend) && !string.Equals(backend, "mochizuki", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("DlssNr.NrBackend must be mochizuki (the verified Mochi 0.1.1 runtime).");
        }
        if (settings.TryGetValue("DlssNr.AmdPlacement", out var placement) && placement is not ("pre" or "post"))
        {
            throw new InvalidOperationException("DlssNr.AmdPlacement must be pre (Before Upscaling) or post (After Upscaling).");
        }
        if (settings.TryGetValue("DlssNr.AmdModelScale", out var scale) &&
            (!int.TryParse(scale, NumberStyles.Integer, CultureInfo.InvariantCulture, out var scaleValue) || scaleValue < 25 || scaleValue > 100))
        {
            throw new InvalidOperationException("DlssNr.AmdModelScale must be an integer between 25 and 100.");
        }
        if (settings.TryGetValue("DlssNr.Passes", out var passes) &&
            (!int.TryParse(passes, NumberStyles.Integer, CultureInfo.InvariantCulture, out var passValue) || passValue < 1 || passValue > 4))
        {
            throw new InvalidOperationException("DlssNr.Passes must be an integer between 1 and 4.");
        }
        if (settings.TryGetValue("DlssNr.AmdInterleave", out var interleave) && interleave is not ("0" or "1"))
        {
            throw new InvalidOperationException("DlssNr.AmdInterleave must be 0 or 1.");
        }
        if (settings.TryGetValue("DlssNr.AmdSharpness", out var sharp) &&
            (!double.TryParse(sharp, NumberStyles.Float, CultureInfo.InvariantCulture, out var sharpValue) || sharpValue < 0 || sharpValue > 1))
        {
            throw new InvalidOperationException("DlssNr.AmdSharpness must be between 0 and 1.");
        }
        foreach (var key in new[] { "DlssNr.Enabled", "DlssNr.AmdDynamicRes", "DlssNr.AmdFoveatedNr" })
        {
            if (settings.TryGetValue(key, out var boolean) && !string.Equals(boolean, "true", StringComparison.OrdinalIgnoreCase) && !string.Equals(boolean, "false", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"{key} must be true or false.");
            }
        }
    }

    public static bool ApplyAmdnrSettings(IniDocument doc, ProfileDefinition profile, IReadOnlyDictionary<string, string>? overrides = null)
    {
        var settings = EffectiveAmdnrSettings(profile, overrides);
        var changed = false;
        foreach (var kv in settings)
        {
            var (section, key) = SplitAmdnrKey(kv.Key);
            changed |= doc.Set(key, kv.Value, section).Changed;
        }
        return changed;
    }

    /// <summary>Semantic comparison helper for tests and verification (all managed keys match).</summary>
    public static IReadOnlyList<string> CompareKcddlssSettings(IReadOnlyDictionary<string, string> expected, IniDocument actual)
    {
        var diffs = new List<string>();
        foreach (var kv in expected)
        {
            var got = actual.Get(kv.Key);
            if (!string.Equals(got, kv.Value, StringComparison.OrdinalIgnoreCase))
            {
                diffs.Add($"{kv.Key}: expected '{kv.Value}', found '{got ?? "<missing>"}'");
            }
        }
        return diffs;
    }

    public static IReadOnlyList<string> CompareAmdnrSettings(IReadOnlyDictionary<string, string> expected, IniDocument actual)
    {
        var diffs = new List<string>();
        foreach (var kv in expected)
        {
            var (section, key) = SplitAmdnrKey(kv.Key);
            var got = actual.Get(key, section);
            if (!ValuesEquivalent(kv.Value, got))
            {
                diffs.Add($"[{section}] {key}: expected '{kv.Value}', found '{got ?? "<missing>"}'");
            }
        }
        return diffs;
    }

    private static bool ValuesEquivalent(string expected, string? actual)
    {
        if (actual is null)
        {
            return false;
        }
        if (string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        if (double.TryParse(expected, NumberStyles.Float, CultureInfo.InvariantCulture, out var e) &&
            double.TryParse(actual, NumberStyles.Float, CultureInfo.InvariantCulture, out var a))
        {
            return Math.Abs(e - a) < 1e-6;
        }
        return false;
    }
}
