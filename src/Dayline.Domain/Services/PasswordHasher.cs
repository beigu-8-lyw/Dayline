using System.Security.Cryptography;

namespace Dayline.Domain.Services;

public static class PasswordHasher
{
    private const int SaltSize = 16;          // 128-bit 随机盐
    private const int KeySize = 32;           // 256-bit 派生密钥
    private const int Iterations = 100_000;   // PBKDF2 迭代次数

    public static string Hash(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
        // 把版本、迭代次数、盐、摘要拼在一起存，方便未来无缝升级算法参数
        return $"v1.{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(key)}";
    }

    public static bool Verify(string password, string storedHash)
    {
        var parts = storedHash.Split('.');
        if (parts.Length != 4 || parts[0] != "v1") return false;
        if (!int.TryParse(parts[1], out int iterations)) return false;

        byte[] salt = Convert.FromBase64String(parts[2]);
        byte[] expectedKey = Convert.FromBase64String(parts[3]);
        byte[] actualKey = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expectedKey.Length);

        // 必须用常量时间比较，防止通过响应时间差做时序攻击
        return CryptographicOperations.FixedTimeEquals(actualKey, expectedKey);
    }
}