using System.Security.Cryptography;
using System.Text;

namespace WarehouseModule.Services;

public static class PasswordHasher
{
    public static string ComputeSha256(string input)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static bool Verify(string plainPassword, string storedHash)
    {
        return string.Equals(ComputeSha256(plainPassword), storedHash, StringComparison.OrdinalIgnoreCase);
    }
}