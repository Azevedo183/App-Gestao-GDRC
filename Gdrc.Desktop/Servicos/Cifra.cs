using System.Security.Cryptography;

namespace Gdrc.Desktop.Servicos;

// formato do ficheiro: sal (16) + nonce (12) + tag (16) + dados cifrados
public static class Cifra
{
    private static byte[] Chave(string password, byte[] sal) =>
        Rfc2898DeriveBytes.Pbkdf2(password, sal, 600_000, HashAlgorithmName.SHA256, 32);

    public static byte[] Cifrar(byte[] dados, string password)
    {
        var sal = RandomNumberGenerator.GetBytes(16);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var tag = new byte[16];
        var cifrado = new byte[dados.Length];

        using var aes = new AesGcm(Chave(password, sal), 16);
        aes.Encrypt(nonce, dados, cifrado, tag);
        return [.. sal, .. nonce, .. tag, .. cifrado];
    }

    public static byte[] Decifrar(byte[] f, string password)
    {
        var dados = new byte[f.Length - 44];
        using var aes = new AesGcm(Chave(password, f[..16]), 16);
        aes.Decrypt(f[16..28], f[44..], f[28..44], dados); // falha se a password estiver errada
        return dados;
    }
}