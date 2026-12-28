using System.IO;
using System.Security.Cryptography;
using System.Windows;

namespace Gdrc.Desktop.Servicos;

public static class Sincronizador
{
    private static SincronizacaoR2 Ligar(ConfigR2 c) => new(c.Conta, c.IdChave, c.Segredo, c.Password);
    private static string Hash(byte[] d) => Convert.ToHexString(SHA256.HashData(d));

    public static void AoArrancar()
    {
        try
        {
            var c = ConfigR2.Ler();
            if (c is null) return;

            using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var r2 = Ligar(c);
            var remoto = Task.Run(() => r2.ObterEtagAsync(limite.Token)).GetAwaiter().GetResult();

            if (remoto is null) { (c with { Etag = null, HashSync = null }).Guardar(); return; }
            if (remoto == c.Etag) return;   // ninguém enviou nada de novo

            if (Hash(Copias.Instantaneo()) != c.HashSync)
            {
                var resposta = MessageBox.Show(
                    "O R2 tem uma versão diferente e este PC também tem dados por enviar.\n\n" +
                    "Sim: usar a versão do R2 (guarda antes uma cópia da local).\n" +
                    "Não: manter a deste PC (substitui a do R2 ao fechar).",
                    "Sincronização", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (resposta == MessageBoxResult.No) { (c with { Etag = remoto }).Guardar(); return; }
            }

            var (dados, etag) = Task.Run(() => r2.DescarregarAsync(limite.Token)).GetAwaiter().GetResult();
            var temp = Path.Combine(Path.GetTempPath(), "gdrc-r2.db");
            File.WriteAllBytes(temp, dados);
            Copias.Restaurar(temp);
            File.Delete(temp);
            (c with { Etag = etag, HashSync = Hash(Copias.Instantaneo()) }).Guardar();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Não foi possível sincronizar. A abrir com os dados deste PC.\n\n" + ex.Message);
        }
    }

    // devolve false se não havia nada de novo para enviar
    public static async Task<bool> EnviarSeMudouAsync(ConfigR2 c)
    {
        var dados = Copias.Instantaneo();
        if (Hash(dados) == c.HashSync) return false;

        using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var etag = await Ligar(c).EnviarAsync(dados, c.Etag, limite.Token);
        (c with { Etag = etag, HashSync = Hash(dados) }).Guardar();
        return true;
    }

    public static void AoFechar()
    {
        try
        {
            var c = ConfigR2.Ler();
            if (c is not null) Task.Run(() => EnviarSeMudouAsync(c)).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Os dados ficaram guardados neste PC, mas não foram enviados.\n\n" + ex.Message);
        }
    }
}