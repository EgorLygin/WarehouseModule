using System.Security.Cryptography;
using System.Text;

namespace WarehouseModule.Services
{
    public static class PasswordHasher
    {
        public static string HashPassword(string password)
        {
            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(password));
            var sb = new StringBuilder(64);
            foreach (byte b in bytes)
                sb.Append(b.ToString("x2"));
            return sb.ToString();
        }

        public static bool VerifyPassword(string password, string storedHash)
        {
            return string.Equals(
                HashPassword(password),
                storedHash,
                StringComparison.OrdinalIgnoreCase);
        }
    }
}