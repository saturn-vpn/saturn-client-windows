namespace Saturn.Platform.Windows;

/// <summary>Resolves the Windows client data directory (SATURN_HOME or %LocalAppData%\Saturn).</summary>
public static class WindowsDataRoot
{
    public const string EnvironmentVariable = "SATURN_HOME";

    public static string Resolve(string? environmentOverride, string localAppData) =>
        !string.IsNullOrWhiteSpace(environmentOverride)
            ? environmentOverride.Trim()
            : Path.Combine(localAppData, "Saturn");

    public static string ResolveFromEnvironment() =>
        Resolve(Environment.GetEnvironmentVariable(EnvironmentVariable),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
}
