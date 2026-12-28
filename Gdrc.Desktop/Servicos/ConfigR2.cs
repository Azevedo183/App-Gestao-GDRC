using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace Gdrc.Desktop.Servicos;

public record ConfigR2(string Conta, string IdChave, string Segredo, string Password, string? Etag = null, string? HashSync = null)
{
    private static string Ficheiro => Path.Combine(App.PastaDados, "r2.bin");

    public void Guardar()
    {
        var dados = ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(this),
            null, DataProtectionScope.CurrentUser);
        Directory.CreateDirectory(App.PastaDados);
        File.WriteAllBytes(Ficheiro, dados);
    }

    public static ConfigR2? Ler()
    {
        if (!File.Exists(Ficheiro)) return null;
        var dados = ProtectedData.Unprotect(File.ReadAllBytes(Ficheiro),
            null, DataProtectionScope.CurrentUser);
        return JsonSerializer.Deserialize<ConfigR2>(dados);
    }
}