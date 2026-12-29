using System.Text;
using Saturn.Core.Models;
using Saturn.Core.Platform;
using Saturn.Core.State;
using Saturn.Platform.Windows;

namespace Saturn.Tests;

public class SecretProtectorTests
{
    [Fact]
    public void Dpapi_Protects_And_Restores_Secrets()
    {
        ISecretProtector protector = new DpapiSecretProtector();
        var encrypted = protector.Protect("p@ssw0rd:with/symbols");
        Assert.StartsWith("dpapi1:", encrypted);
        Assert.DoesNotContain("p@ssw0rd", encrypted);
        Assert.Equal("p@ssw0rd:with/symbols", protector.Unprotect(encrypted));
        Assert.Equal("", protector.Protect(""));
        Assert.Equal("", protector.Protect(null));
        Assert.Equal("", protector.Unprotect(""));
        Assert.Equal("", protector.Unprotect(null));
    }

    [Fact]
    public void Dpapi_Preserves_Undecryptable_Records_Instead_Of_Wiping_Secrets()
    {
        var protector = new DpapiSecretProtector();
        var undecryptable = "dpapi1:" + Convert.ToBase64String(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });
        var malformed = "dpapi1:!!!not-base64!!!";

        var unprotected = protector.Unprotect(undecryptable);
        Assert.Equal(undecryptable, unprotected);
        Assert.Equal(undecryptable, protector.Protect(unprotected));

        var unprotectedMalformed = protector.Unprotect(malformed);
        Assert.Equal(malformed, unprotectedMalformed);
        Assert.Equal(malformed, protector.Protect(unprotectedMalformed));
    }

    [Fact]
    public void AppState_Save_Preserves_Undecryptable_Dpapi_Records_On_Disk()
    {
        var root = Path.Combine(Path.GetTempPath(), "saturn-dpapi-" + Guid.NewGuid().ToString("N"));
        try
        {
            var paths = new AppPaths(root, Path.Combine(root, "engine"));
            paths.EnsureRoot();
            var undecryptableKey = "dpapi1:" + Convert.ToBase64String(new byte[] { 9, 8, 7, 6, 5, 4, 3, 2, 1 });
            File.WriteAllText(paths.ProfilesFile, $$"""
                [
                  {
                    "Name": "Preserved",
                    "DevicePrivateKeyEncrypted": "{{undecryptableKey}}",
                    "Endpoint": {
                      "Hostname": "vpn.example.com",
                      "Addresses": ["203.0.113.10:443"]
                    }
                  }
                ]
                """);

            var state = new AppState(paths, new DpapiSecretProtector());
            var profile = Assert.Single(state.Profiles);
            Assert.Equal(undecryptableKey, profile.Endpoint.DevicePrivateKey);

            state.SaveProfiles();
            var json = File.ReadAllText(paths.ProfilesFile);
            Assert.Contains(undecryptableKey, json);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { /* ignore */ }
        }
    }

    [Fact]
    public void Portable_Fallback_Protects_And_Reads_Legacy_Plain_Values()
    {
        var protector = new Base64SecretProtector();
        var encrypted = protector.Protect("p@ssw0rd");
        Assert.StartsWith("plain1:", encrypted);
        Assert.DoesNotContain("p@ssw0rd", encrypted);
        Assert.Equal("p@ssw0rd", protector.Unprotect(encrypted));

        // Windows and portable implementations both accept legacy plain1 values.
        ISecretProtector dpapi = new DpapiSecretProtector();
        var plain = "plain1:" + Convert.ToBase64String(Encoding.UTF8.GetBytes("fallback"));
        Assert.Equal("fallback", dpapi.Unprotect(plain));
        Assert.Equal("fallback", protector.Unprotect(plain));
        Assert.Equal("raw", protector.Unprotect("raw"));
        Assert.Equal("", protector.Unprotect(""));
        Assert.Equal("", protector.Protect(""));
    }
}
