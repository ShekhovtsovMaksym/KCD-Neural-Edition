namespace KcdNeuralEdition.Core;

/// <summary>
/// Product identity constants. Version and ReleaseTag are generated at build time from the single
/// <c>KcdNeuralVersion</c> property in <c>Directory.Build.props</c> (see AppInfo.Version.g.cs generation in the
/// Core project). Do not hardcode the version anywhere else in code.
/// </summary>
public static partial class AppInfo
{
    public const string ProductName = "KCD Neural Edition";
    public const string RepositoryName = "KCD-Neural-Edition";
    public const string GameTitle = "Kingdom Come: Deliverance";
    public const string SupportedGameVersion = "1.9.8";
}
