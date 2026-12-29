using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Microsoft.Win32;
using Saturn.Core.Platform;
using Saturn.Platform.Windows;

namespace Saturn.Tests;

public class WindowsPlatformTests
{
    [Fact]
    public async Task WindowsProcessResolver_Resolves_Current_Process_For_Loopback_Tcp_Connection()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var listenerPort = ((IPEndPoint)listener.LocalEndpoint).Port;

        var acceptTask = listener.AcceptTcpClientAsync();
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, listenerPort);
        using var accepted = await acceptTask;

        var localEndPoint = (IPEndPoint)client.Client.LocalEndPoint!;
        var resolver = new WindowsProcessResolver();
        var resolved = resolver.GetProcessName(localEndPoint, listenerPort);
        var expected = Process.GetCurrentProcess().ProcessName;

        Assert.Equal(expected, resolved, ignoreCase: true);

        // Cached lookup and unused listener port check.
        Assert.Equal(expected, resolver.GetProcessName(localEndPoint, listenerPort));
        Assert.Null(resolver.GetProcessName(new IPEndPoint(IPAddress.Loopback, 1), TestUtil.FreeTcpPort()));
    }

    [Fact]
    public void WindowsPrivilegeService_Reports_Capability_And_ExecutablePath()
    {
        var privileges = new WindowsPrivilegeService();
        Assert.True(privileges.IsElevationSupported);
        Assert.False(string.IsNullOrWhiteSpace(privileges.ExecutablePath));
        _ = privileges.IsElevated;
    }

    [Fact]
    public void WindowsTrafficMeter_Handles_Blank_And_Existing_Interfaces()
    {
        var meter = new WindowsTrafficMeter();
        Assert.Equal(default, meter.Read(""));
        Assert.Equal(default, meter.Read("   "));

        var firstNic = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault();
        if (firstNic != null)
        {
            var counters = meter.Read(firstNic.Name);
            Assert.True(counters.Received >= 0);
            Assert.True(counters.Sent >= 0);
        }
    }

    [Fact]
    public void WindowsStartupService_Toggles_Isolated_Run_Key()
    {
        var runKey = @"Software\Saturn\Tests\Run_" + Guid.NewGuid().ToString("N");
        try
        {
            var startup = new WindowsStartupService(new StubPrivilegeService(), runKey);
            Assert.True(startup.IsSupported);
            Assert.False(startup.IsEnabled());

            startup.SetEnabled(true);
            Assert.True(startup.IsEnabled());

            startup.SetEnabled(false);
            Assert.False(startup.IsEnabled());
        }
        finally
        {
            try { Registry.CurrentUser.DeleteSubKeyTree(runKey, throwOnMissingSubKey: false); } catch { /* ignore */ }
        }
    }

    [Fact]
    public void WindowsProtocolService_Registers_And_Unregisters_In_Isolated_Classes_Key()
    {
        var classesPrefix = @"Software\Saturn\Tests\Classes_" + Guid.NewGuid().ToString("N");
        try
        {
            var protocol = new WindowsProtocolService(new StubPrivilegeService(), classesPrefix);
            Assert.True(protocol.IsSupported);
            Assert.False(protocol.IsRegistered());

            protocol.Register();
            Assert.True(protocol.IsRegistered());

            protocol.Unregister();
            Assert.False(protocol.IsRegistered());
        }
        finally
        {
            try { Registry.CurrentUser.DeleteSubKeyTree(classesPrefix, throwOnMissingSubKey: false); } catch { /* ignore */ }
        }
    }

    private sealed class StubPrivilegeService : IPrivilegeService
    {
        public bool IsElevated => false;
        public bool IsElevationSupported => true;
        public string ExecutablePath => @"C:\Program Files\Saturn\Saturn.exe";
        public bool RelaunchElevated(string arguments) => false;
    }
}
