using System.Security.Cryptography;
using System.Text;

namespace WarehouseModule.Services;

public static class PasswordHasher
{
    // 256-битный ключ шифрования AES для защищённого хранения паролей
    private static readonly byte[] AesKey =
        SHA256.HashData(Encoding.UTF8.GetBytes("WarehouseModule_LocalVault_Key_2026"));

    public static string ComputeSha256(string input)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static bool Verify(string plainPassword, string storedHash)
    {
        return string.Equals(ComputeSha256(plainPassword), storedHash, StringComparison.OrdinalIgnoreCase);
    }

    public static string Encrypt(string plainText)
    {
        using var aes = Aes.Create();
        aes.Key = AesKey;
        aes.GenerateIV();

        using var encryptor = aes.CreateEncryptor(aes.Key, aes.IV);
        byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
        byte[] cipherBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);

        byte[] result = new byte[aes.IV.Length + cipherBytes.Length];
        Buffer.BlockCopy(aes.IV, 0, result, 0, aes.IV.Length);
        Buffer.BlockCopy(cipherBytes, 0, result, aes.IV.Length, cipherBytes.Length);

        return Convert.ToBase64String(result);
    }

    public static string Decrypt(string encryptedBase64)
    {
        if (string.IsNullOrWhiteSpace(encryptedBase64))
            return "(недоступно)";

        byte[] fullCipher = Convert.FromBase64String(encryptedBase64);
        using var aes = Aes.Create();
        aes.Key = AesKey;

        byte[] iv = new byte[16];
        byte[] cipherBytes = new byte[fullCipher.Length - 16];
        Buffer.BlockCopy(fullCipher, 0, iv, 0, 16);
        Buffer.BlockCopy(fullCipher, 16, cipherBytes, 0, cipherBytes.Length);
        aes.IV = iv;

        using var decryptor = aes.CreateDecryptor(aes.Key, aes.IV);
        byte[] plainBytes = decryptor.TransformFinalBlock(cipherBytes, 0, cipherBytes.Length);
        return Encoding.UTF8.GetString(plainBytes);
    }
}