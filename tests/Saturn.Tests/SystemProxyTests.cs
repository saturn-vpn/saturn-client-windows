using Microsoft.Win32;
using Saturn.Platform.Windows;

namespace Saturn.Tests;

public class SystemProxyTests
{
    [Fact]
    public void Enable_Disable_And_Restore_Use_Isolated_Registry_Key_Without_Mutating_Live_Settings()
    {
        var testKeyPath = @"Software\Saturn\Tests\InternetSettings_" + Guid.NewGuid().ToString("N");
        var proxy = new WindowsSystemProxy(testKeyPath, notifyWinInet: false);
        try
        {
            var initial = proxy.Capture();
            Assert.False(initial.Existed);

            using (var seed = Registry.CurrentUser.CreateSubKey(testKeyPath, writable: true)!)
            {
                seed.SetValue("ProxyEnable", 0, RegistryValueKind.DWord);
                seed.SetValue("ProxyServer", "10.0.0.2:8080", RegistryValueKind.String);
                seed.SetValue("AutoConfigURL", "https://example.invalid/proxy.pac", RegistryValueKind.String);
            }

            var snapshot = proxy.Capture();
            Assert.True(snapshot.Existed);
            Assert.Equal(0, snapshot.ProxyEnable);
            Assert.Equal("10.0.0.2:8080", snapshot.ProxyServer);
            Assert.Equal("https://example.invalid/proxy.pac", snapshot.AutoConfigUrl);

            proxy.Enable("127.0.0.1:19999");
            Assert.True(proxy.IsOurProxyActive("127.0.0.1:19999"));
            Assert.False(proxy.IsOurProxyActive("127.0.0.1:19998"));

            using (var enabled = Registry.CurrentUser.OpenSubKey(testKeyPath))
            {
                var server = enabled?.GetValue("ProxyServer") as string;
                Assert.Contains("http=127.0.0.1:19999", server);
                Assert.Contains("https=127.0.0.1:19999", server);
                Assert.Contains("socks=127.0.0.1:19999", server);
                Assert.Equal(1, enabled?.GetValue("ProxyEnable") as int?);
                Assert.Null(enabled?.GetValue("AutoConfigURL"));
            }

            proxy.Disable();
            Assert.False(proxy.IsOurProxyActive("127.0.0.1:19999"));

            proxy.Restore(snapshot);
            using var restored = Registry.CurrentUser.OpenSubKey(testKeyPath);
            Assert.Equal("10.0.0.2:8080", restored?.GetValue("ProxyServer") as string ?? "");
            Assert.Equal(0, restored?.GetValue("ProxyEnable") as int? ?? 0);
            Assert.Equal("https://example.invalid/proxy.pac", restored?.GetValue("AutoConfigURL") as string ?? "");
        }
        finally
        {
            try { Registry.CurrentUser.DeleteSubKeyTree(testKeyPath, throwOnMissingSubKey: false); } catch { /* ignore */ }
        }
    }
}
