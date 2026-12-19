using System.Security.Cryptography;
using System.Text;

namespace VoidNet;


public static class PasswordHasher {

    private const int SaltSize = 32;
    private const int HashSize = 32;
    /// Iteration count for newly created/updated hashes (OWASP 2023 PBKDF2-SHA256).
    public const int HashIterations = 600000;
    /// Old accounts in logins.dt have no iteration field and used this count.
    public const int LegacyIterations = 100000;
    private const int MaxIterations = 5_000_000;
    private const int Iterations = HashIterations;

    public static void Create (string password, out byte[] hash, out byte[] salt) {
        salt = RandomNumberGenerator.GetBytes(SaltSize);
        hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            HashSize
        );
    }
    public static void Create (string password, out string hash, out string salt) {
        byte[] saltB = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] hashB = Rfc2898DeriveBytes.Pbkdf2(
            password,
            saltB,
            Iterations,
            HashAlgorithmName.SHA256,
            HashSize
        );
        hash = Convert.ToBase64String(hashB);
        salt = Convert.ToBase64String(saltB);
    }


    public static bool Verify (string password, byte[] hash, byte[] salt, int iterations = HashIterations) {
        if (iterations <= 0) iterations = LegacyIterations;
        if (iterations < LegacyIterations || iterations > MaxIterations) return false;

        byte[] computedHash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            iterations,
            HashAlgorithmName.SHA256,
            HashSize
        );
        return CryptographicOperations.FixedTimeEquals(computedHash, hash);
    }
    public static bool Verify (string password, ClientInfo clientInfo) {
        try {
            byte[] hash = Convert.FromBase64String(clientInfo.hash);
            byte[] salt = Convert.FromBase64String(clientInfo.salt);
            if (hash.Length != HashSize || salt.Length < 8) return false;
            return PasswordHasher.Verify(password, hash, salt, clientInfo.hashIterations);
        } catch {
            return false;
        }
    }

}