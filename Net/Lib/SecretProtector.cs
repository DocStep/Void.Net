using System;
using System.Runtime.InteropServices;
using System.Text;

namespace VoidNet;

/// <summary>
/// Protects locally stored secrets (currently the saved login password in config.json).
/// On Windows this uses DPAPI (CryptProtectData) tied to the current user account.
/// On other platforms it currently falls back to plaintext; hook up Keychain /
/// Keystore / libsecret there when those targets are enabled.
/// </summary>
public static class SecretProtector {
    private const string DpapiPrefix = "dpapi:";

    [StructLayout(LayoutKind.Sequential)]
    private struct DATA_BLOB {
        public int cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData (ref DATA_BLOB pDataIn, string szDataDescr,
        IntPtr pOptionalEntropy, IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags, out DATA_BLOB pDataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptUnprotectData (ref DATA_BLOB pDataIn, IntPtr ppszDataDescr,
        IntPtr pOptionalEntropy, IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags, out DATA_BLOB pDataOut);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree (IntPtr hMem);

    private const int CRYPTPROTECT_UI_FORBIDDEN = 0x1;

    public static string Protect (string plain) {
        if (string.IsNullOrEmpty(plain)) return string.Empty;
        if (!OperatingSystem.IsWindows()) return plain;

        byte[] input = Encoding.UTF8.GetBytes(plain);
        IntPtr inputPtr = Marshal.AllocHGlobal(input.Length);
        DATA_BLOB inputBlob = default;
        DATA_BLOB outputBlob = default;
        try {
            Marshal.Copy(input, 0, inputPtr, input.Length);
            inputBlob.cbData = input.Length;
            inputBlob.pbData = inputPtr;

            if (!CryptProtectData(ref inputBlob, null, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
                    CRYPTPROTECT_UI_FORBIDDEN, out outputBlob))
                return plain;

            byte[] encrypted = new byte[outputBlob.cbData];
            Marshal.Copy(outputBlob.pbData, encrypted, 0, outputBlob.cbData);
            return DpapiPrefix + Convert.ToBase64String(encrypted);
        } catch {
            return plain;
        } finally {
            if (outputBlob.pbData != IntPtr.Zero) LocalFree(outputBlob.pbData);
            if (inputPtr != IntPtr.Zero) Marshal.FreeHGlobal(inputPtr);
            Array.Clear(input, 0, input.Length);
        }
    }

    public static string Unprotect (string stored) {
        if (string.IsNullOrEmpty(stored)) return string.Empty;
        if (!stored.StartsWith(DpapiPrefix, StringComparison.Ordinal))
            return stored; /// Legacy plaintext value from older config.json

        if (!OperatingSystem.IsWindows()) return string.Empty;

        byte[] encrypted;
        try {
            encrypted = Convert.FromBase64String(stored.Substring(DpapiPrefix.Length));
        } catch {
            return string.Empty;
        }

        IntPtr inputPtr = Marshal.AllocHGlobal(encrypted.Length);
        DATA_BLOB inputBlob = default;
        DATA_BLOB outputBlob = default;
        try {
            Marshal.Copy(encrypted, 0, inputPtr, encrypted.Length);
            inputBlob.cbData = encrypted.Length;
            inputBlob.pbData = inputPtr;

            if (!CryptUnprotectData(ref inputBlob, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
                    CRYPTPROTECT_UI_FORBIDDEN, out outputBlob))
                return string.Empty;

            byte[] plainBytes = new byte[outputBlob.cbData];
            Marshal.Copy(outputBlob.pbData, plainBytes, 0, outputBlob.cbData);
            string plain = Encoding.UTF8.GetString(plainBytes);
            Array.Clear(plainBytes, 0, plainBytes.Length);
            return plain;
        } catch {
            return string.Empty;
        } finally {
            if (outputBlob.pbData != IntPtr.Zero) LocalFree(outputBlob.pbData);
            if (inputPtr != IntPtr.Zero) Marshal.FreeHGlobal(inputPtr);
        }
    }
}
