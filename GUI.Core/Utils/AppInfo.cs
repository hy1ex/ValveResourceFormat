namespace GUI.Utils;

/// <summary>
/// Build information and services that only the front end that started the program can supply.
/// </summary>
/// <remarks>
/// Set every member before <see cref="Settings.Load"/> is called.
/// </remarks>
public static class AppInfo
{
    /// <summary>Gets or sets the product version, the assembly informational version including the commit suffix.</summary>
    public static string ProductVersion { get; set; } = string.Empty;

    /// <summary>Gets or sets the update channel that built this binary.</summary>
    public static Settings.UpdateChannel Channel { get; set; }

    /// <summary>Gets or sets whether this run is driven by automation, which keeps settings out of the settings file.</summary>
    public static bool AutomationEnabled { get; set; }

    /// <summary>Gets or sets the sink for error messages, no-op until a front end assigns one.</summary>
    public static Action<string, string> LogError { get; set; } = static (_, _) => { };

    /// <summary>Gets or sets the sink for informational messages, no-op until a front end assigns one.</summary>
    public static Action<string, string> LogInfo { get; set; } = static (_, _) => { };
}
