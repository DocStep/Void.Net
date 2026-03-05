using System;
using System.Collections.Generic;
using System.Text;
using System.Security.Cryptography;

namespace VoidNet;


internal static class Crypt {

    internal const string password = "blocked";


    /*internal static string Encrypt (string plainText, string password) {
        byte[] salt = RandomNumberGenerator.GetBytes(16);

        using var key = new Rfc2898DeriveBytes(password, salt, 100_000, HashAlgorithmName.SHA256);
        using var aes = Aes.Create();

        aes.KeySize = 256;
        aes.Key = key.GetBytes(32);
        aes.GenerateIV();

        using var encryptor = aes.CreateEncryptor();
        byte[] inputBytes = Encoding.UTF8.GetBytes(plainText);
        byte[] cipherText = encryptor.TransformFinalBlock(inputBytes, 0, inputBytes.Length);

        /// format: salt + iv + data
        byte[] result = new byte[salt.Length + aes.IV.Length + cipherText.Length];
        Buffer.BlockCopy(salt, 0, result, 0, salt.Length);
        Buffer.BlockCopy(aes.IV, 0, result, salt.Length, aes.IV.Length);
        Buffer.BlockCopy(cipherText, 0, result, salt.Length + aes.IV.Length, cipherText.Length);

        return Convert.ToBase64String(result);
    }

    internal static string Decrypt (string encryptedText, string password) {
        byte[] data = Convert.FromBase64String(encryptedText);

        byte[] salt = data[..16];
        byte[] iv = data[16..32];
        byte[] cipherText = data[32..];

        using var key = new Rfc2898DeriveBytes(password, salt, 100_000, HashAlgorithmName.SHA256);
        using var aes = Aes.Create();

        aes.KeySize = 256;
        aes.Key = key.GetBytes(32);
        aes.IV = iv;

        using var decryptor = aes.CreateDecryptor();
        byte[] plainBytes = decryptor.TransformFinalBlock(cipherText, 0, cipherText.Length);

        return Encoding.UTF8.GetString(plainBytes);
    }*/


    private static readonly byte[] Mask = Encoding.UTF8.GetBytes("cZX\\%[%!9^/~K^h#,j)hA3|gEnA|ejnZ=4pZFj^kqax_&K.:H_cHaG'alK./ujm:");

    public static byte[] Encrypt (byte[] data) {
        byte[] result = new byte[data.Length];
        for (int i = 0; i < data.Length; i++)
            result[i] = (byte)(data[i] ^ Mask[i % Mask.Length]);
        return result;
    }
    public static byte[] EncryptString (string text) => Encrypt(Encoding.UTF8.GetBytes(text));
    public static string EncryptToString (string text) => Convert.ToBase64String(EncryptString(text));


    public static byte[] Decrypt (byte[] cipher) => Encrypt(cipher);
    public static string DecryptToString (byte[] cipher) => Encoding.UTF8.GetString(Encrypt(cipher));
    public static string DecryptFromString (string base64) => DecryptToString(Convert.FromBase64String(base64));


}
