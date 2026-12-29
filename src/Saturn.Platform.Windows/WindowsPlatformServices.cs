using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Security.Principal;
using Microsoft.Win32;
using Saturn.Core.Platform;

namespace Saturn.Platform.Windows;

public sealed class WindowsPrivilegeService : IPrivilegeService
{
    public bool IsElevationSupported => true;

    public bool IsElevated
    {
        get
        {
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                var principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }
    }

    public string ExecutablePath
    {
        get
        {
            var path = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path)) return path;
            return Path.Combine(AppContext.BaseDirectory, "Saturn.exe");
        }
    }

    public bool RelaunchElevated(string arguments)
    {
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = ExecutablePath,
                Arguments = arguments,
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = AppContext.BaseDirectory,
            };
            Process.Start(startInfo);
            return true;
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return false;
        }
        catch
        {
            return false;
        }
    }
}

public sealed class WindowsStartupService : IStartupService
{
    private const string DefaultRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Saturn";
    private readonly IPrivilegeService _privileges;
    private readonly string _runKey;

    public WindowsStartupService(IPrivilegeService privileges)
        : this(privileges, DefaultRunKey)
    {
    }

    internal WindowsStartupService(IPrivilegeService privileges, string runKey)
    {
        _privileges = privileges;
        _runKey = runKey;
    }

    public bool IsSupported => true;

    public bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(_runKey, false);
        return key?.GetValue(ValueName) is string value && value.Length > 0;
    }

    public void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(_runKey, true);
        if (key == null) return;
        if (enabled)
            key.SetValue(ValueName, $"\"{_privileges.ExecutablePath}\" --autostart --minimized", RegistryValueKind.String);
        else
            key.DeleteValue(ValueName, false);
    }
}

public sealed class WindowsProtocolService : IUrlProtocolService
{
    private const string DefaultClassesKeyPrefix = @"Software\Classes";
    private static readonly string[] Schemes = ["saturn"];
    private readonly IPrivilegeService _privileges;
    private readonly string _classesKeyPrefix;

    public WindowsProtocolService(IPrivilegeService privileges)
        : this(privileges, DefaultClassesKeyPrefix)
    {
    }

    internal WindowsProtocolService(IPrivilegeService privileges, string classesKeyPrefix)
    {
        _privileges = privileges;
        _classesKeyPrefix = classesKeyPrefix.TrimEnd('\\');
    }

    public bool IsSupported => true;

    public bool IsRegistered() => Schemes.All(IsSchemeRegistered);

    /// <summary>Command line registered for saturn:// links; %1 is substituted by Windows with the full URI.</summary>
    public static string BuildOpenCommand(string executablePath) =>
        $"\"{executablePath}\" --import \"%1\"";

    public void Register()
    {
        foreach (var scheme in Schemes)
        {
            using var root = Registry.CurrentUser.CreateSubKey($@"{_classesKeyPrefix}\{scheme}", true);
            if (root == null) continue;
            root.SetValue(null, "URL:Saturn deep link");
            root.SetValue("URL Protocol", "");
            using var icon = root.CreateSubKey("DefaultIcon");
            icon?.SetValue(null, $"\"{_privileges.ExecutablePath}\",0");
            using var command = root.CreateSubKey(@"shell\open\command");
            command?.SetValue(null, BuildOpenCommand(_privileges.ExecutablePath));
        }
    }

    public void Unregister()
    {
        foreach (var scheme in Schemes)
        {
            if (!IsSchemeRegistered(scheme)) continue;
            try { Registry.CurrentUser.DeleteSubKeyTree($@"{_classesKeyPrefix}\{scheme}", false); } catch { /* ignore */ }
        }
    }

    private bool IsSchemeRegistered(string scheme)
    {
        using var key = Registry.CurrentUser.OpenSubKey($@"{_classesKeyPrefix}\{scheme}\shell\open\command", false);
        return key?.GetValue(null) is string value &&
               value.Contains(_privileges.ExecutablePath, StringComparison.OrdinalIgnoreCase);
    }
}

public sealed class WindowsTrafficMeter : ITrafficMeter
{
    public AdapterCounters Read(string adapterName)
    {
        if (string.IsNullOrWhiteSpace(adapterName)) return default;
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (!nic.Name.Contains(adapterName, StringComparison.OrdinalIgnoreCase) &&
                    !(nic.Description ?? "").Contains(adapterName, StringComparison.OrdinalIgnoreCase) &&
                    !(nic.Id ?? "").Contains(adapterName, StringComparison.OrdinalIgnoreCase))
                    continue;
                var stats = nic.GetIPStatistics();
                return new AdapterCounters(stats.BytesReceived, stats.BytesSent);
            }
        }
        catch
        {
            // ignore
        }
        return default;
    }
}
