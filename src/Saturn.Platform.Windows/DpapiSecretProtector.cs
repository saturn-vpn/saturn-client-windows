using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Saturn.Core.Platform;
using Saturn.Core.Utils;

namespace Saturn.Platform.Windows;

/// <summary>Windows DPAPI adapter for secrets stored on disk (current user scope).</summary>
public sealed class DpapiSecretProtector : ISecretProtector
{
    private const string Prefix = "dpapi1:";
    private const int CryptProtectUiForbidden = 0x1;
    private const int MaxPreservedUndecryptable = 1024;
    private readonly ConcurrentDictionary<string, byte> _preservedUndecryptable = new(StringComparer.Ordinal);

    public string Protect(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        if (_preservedUndecryptable.ContainsKey(value)) return value;

        var data = Encoding.UTF8.GetBytes(value);
        var input = new DataBlob();
        var output = new DataBlob();
        byte[]? encrypted = null;
        try
        {
            input.Data = Marshal.AllocHGlobal(data.Length);
            input.Size = data.Length;
            Marshal.Copy(data, 0, input.Data, data.Length);

            if (!CryptProtectData(ref input, "Saturn", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, ref output))
            {
                var error = Marshal.GetLastWin32Error();
                AppLog.Error("security", $"DPAPI CryptProtectData failed with Win32 error {error}.");
                throw new CryptographicException($"DPAPI CryptProtectData failed with Win32 error {error}.");
            }

            encrypted = new byte[output.Size];
            if (output.Size > 0) Marshal.Copy(output.Data, encrypted, 0, output.Size);
            return Prefix + Convert.ToBase64String(encrypted);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(data);
            if (encrypted != null) CryptographicOperations.ZeroMemory(encrypted);
            if (input.Data != IntPtr.Zero)
            {
                ZeroUnmanaged(input.Data, input.Size);
                Marshal.FreeHGlobal(input.Data);
            }
            if (output.Data != IntPtr.Zero)
            {
                ZeroUnmanaged(output.Data, output.Size);
                LocalFree(output.Data);
            }
        }
    }

    public string Unprotect(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";

        if (value.StartsWith(Base64SecretProtector.Prefix, StringComparison.Ordinal))
        {
            byte[]? plainBytes = null;
            try
            {
                plainBytes = Convert.FromBase64String(value[Base64SecretProtector.Prefix.Length..]);
                return Encoding.UTF8.GetString(plainBytes);
            }
            catch (FormatException ex)
            {
                AppLog.Warn("security", "Preserving undecryptable legacy secret record: " + ex.Message);
                RememberUndecryptable(value);
                return value;
            }
            finally
            {
                if (plainBytes != null) CryptographicOperations.ZeroMemory(plainBytes);
            }
        }

        if (!value.StartsWith(Prefix, StringComparison.Ordinal)) return value;

        byte[] encrypted;
        try
        {
            encrypted = Convert.FromBase64String(value[Prefix.Length..]);
        }
        catch (FormatException ex)
        {
            AppLog.Warn("security", "Preserving malformed DPAPI secret record: " + ex.Message);
            RememberUndecryptable(value);
            return value;
        }

        var input = new DataBlob();
        var output = new DataBlob();
        byte[]? data = null;
        try
        {
            input.Data = Marshal.AllocHGlobal(encrypted.Length);
            input.Size = encrypted.Length;
            if (encrypted.Length > 0) Marshal.Copy(encrypted, 0, input.Data, encrypted.Length);

            if (!CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, ref output))
            {
                var error = Marshal.GetLastWin32Error();
                AppLog.Warn("security", $"DPAPI CryptUnprotectData failed (Win32 error {error}); preserving encrypted record.");
                RememberUndecryptable(value);
                return value;
            }

            data = new byte[output.Size];
            if (output.Size > 0) Marshal.Copy(output.Data, data, 0, output.Size);
            return Encoding.UTF8.GetString(data);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(encrypted);
            if (data != null) CryptographicOperations.ZeroMemory(data);
            if (input.Data != IntPtr.Zero)
            {
                ZeroUnmanaged(input.Data, input.Size);
                Marshal.FreeHGlobal(input.Data);
            }
            if (output.Data != IntPtr.Zero)
            {
                ZeroUnmanaged(output.Data, output.Size);
                LocalFree(output.Data);
            }
        }
    }

    private void RememberUndecryptable(string record)
    {
        if (_preservedUndecryptable.Count >= MaxPreservedUndecryptable)
            _preservedUndecryptable.Clear();
        _preservedUndecryptable[record] = 0;
    }

    private static void ZeroUnmanaged(IntPtr ptr, int size)
    {
        for (var i = 0; i < size; i++)
            Marshal.WriteByte(ptr, i, 0);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int Size;
        public IntPtr Data;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(ref DataBlob dataIn, string description, IntPtr entropy,
        IntPtr reserved, IntPtr prompt, int flags, ref DataBlob dataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptUnprotectData(ref DataBlob dataIn, IntPtr description, IntPtr entropy,
        IntPtr reserved, IntPtr prompt, int flags, ref DataBlob dataOut);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr handle);
}
