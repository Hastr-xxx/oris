using System.Text;

namespace AliasGame.Shared.Protocol;

public static class CryptoHelper
{
    private static readonly byte[] Key = Encoding.UTF8.GetBytes("AliasGameSecretKey2026!");

    public static string Encrypt(string plainText)
    {
        byte[] data = Encoding.UTF8.GetBytes(plainText);
        byte[] result = new byte[data.Length];

        for (int i = 0; i < data.Length; i++)
            result[i] = (byte)(data[i] ^ Key[i % Key.Length]);

        return Convert.ToBase64String(result);
    }

    public static string Decrypt(string cipherText)
    {
        byte[] data = Convert.FromBase64String(cipherText);
        byte[] result = new byte[data.Length];

        for (int i = 0; i < data.Length; i++)
            result[i] = (byte)(data[i] ^ Key[i % Key.Length]);

        return Encoding.UTF8.GetString(result);
    }
}