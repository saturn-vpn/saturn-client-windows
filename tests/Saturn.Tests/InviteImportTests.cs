using Saturn.AppLogic;
using Saturn.Core.Crypto;
using Saturn.Core.DeepLink;
using Saturn.Core.Models;
using Saturn.Core.Platform;
using Saturn.Core.State;
using Saturn.Platform.Windows;

namespace Saturn.Tests;

public class InviteImportTests
{
    [Fact]
    public void WindowsDataRoot_Uses_SaturnHome_Override_And_Default()
    {
        var defaultRoot = Path.Combine(@"C:\Users\tester\AppData\Local", "Saturn");
        Assert.Equal(@"D:\SaturnPortable", WindowsDataRoot.Resolve(@"D:\SaturnPortable", @"C:\Users\tester\AppData\Local"));
        Assert.Equal(defaultRoot, WindowsDataRoot.Resolve("", @"C:\Users\tester\AppData\Local"));
        Assert.Equal(defaultRoot, WindowsDataRoot.Resolve(null, @"C:\Users\tester\AppData\Local"));
    }

    [Fact]
    public void WindowsProtocolService_Registers_Saturn_Open_Command()
    {
        var command = WindowsProtocolService.BuildOpenCommand(@"C:\Program Files\Saturn\Saturn.exe");
        Assert.Equal("\"C:\\Program Files\\Saturn\\Saturn.exe\" --import \"%1\"", command);
        Assert.StartsWith("\"", command);
        Assert.Contains("\"%1\"", command);
    }

    [Fact]
    public async Task InviteFlow_WithSaturnHome_PersistsOneSelectedProfile_WithoutTouchingEngine()
    {
        var root = Path.Combine(Path.GetTempPath(), "saturn-home-" + Guid.NewGuid().ToString("N"));
        var previous = Environment.GetEnvironmentVariable("SATURN_HOME");
        try
        {
            Environment.SetEnvironmentVariable("SATURN_HOME", root);
            var resolved = WindowsDataRoot.ResolveFromEnvironment();
            Assert.Equal(root, resolved);
            var paths = new AppPaths(resolved, Path.Combine(resolved, "engine"));
            paths.EnsureRoot();
            var state = new AppState(paths, new Base64SecretProtector());
            var backend = new ThrowingBackend();
            await using var connection = new ConnectionController(state, backend, paths,
                new UnsupportedSystemProxy(), new StubPrivileges(), new StubProbe(), new ImmediateUiDispatcher());
            var (priv, _) = Ed25519.GenerateKeyPair();
            var link = DeepLinkCodec.Encode(new EndpointConfig
            {
                Hostname = "vpn.example.com",
                CustomSni = "vpn.example.com",
                Addresses = ["203.0.113.10:443"],
                DevicePrivateKey = priv,
            }, "Work VPN");

            var first = await connection.Invites.HandleAsync(link);
            var second = await connection.Invites.HandleAsync(link);

            Assert.True(first.ProfileSaved);
            Assert.True(first.Created);
            Assert.True(first.CanConnect);
            Assert.False(second.Created);
            Assert.True(second.Updated);
            Assert.Equal(first.Profile!.Id, second.Profile!.Id);
            Assert.Single(state.Profiles);
            Assert.Equal(state.Profiles[0].Id, state.Settings.LastProfileId);
            Assert.True(File.Exists(Path.Combine(root, "profiles.json")));
            Assert.True(File.Exists(Path.Combine(root, "settings.json")));
            Assert.Equal(0, backend.CreateSessionCalls);

            var reloaded = new AppState(paths, new Base64SecretProtector());
            var persisted = Assert.Single(reloaded.Profiles);
            Assert.Equal(first.Profile.Id, persisted.Id);
            Assert.Equal("Work VPN", persisted.Name);
            Assert.Equal(priv, persisted.DevicePrivateKey);
            Assert.Equal(persisted.Id, reloaded.Settings.LastProfileId);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SATURN_HOME", previous);
            try { Directory.Delete(root, recursive: true); } catch { /* ignore */ }
        }
    }

    private sealed class ThrowingBackend : IVpnBackend
    {
        public int CreateSessionCalls { get; private set; }

        public IVpnSession CreateSession(VpnSessionRequest request)
        {
            CreateSessionCalls++;
            throw new InvalidOperationException("The engine must not be started by InviteFlow.");
        }

        public void RecoverStaleProcesses(AppSettings settings) { }
    }

    private sealed class StubPrivileges : IPrivilegeService
    {
        public bool IsElevated => true;
        public bool IsElevationSupported => true;
        public string ExecutablePath => "Saturn.exe";
        public bool RelaunchElevated(string arguments) => false;
    }

    private sealed class StubProbe : INetworkProbe
    {
        public Task<int> TcpPingAsync(string host, int port, int timeoutMs = 3000,
            CancellationToken cancellationToken = default) => Task.FromResult(-1);

        public Task<string> GetExternalIpAsync(string? proxyHostPort = null,
            CancellationToken cancellationToken = default) => Task.FromResult("");
    }
}
