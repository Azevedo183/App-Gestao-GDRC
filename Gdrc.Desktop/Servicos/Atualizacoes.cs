using Velopack;
using Velopack.Sources;

namespace Gdrc.Desktop.Servicos;

public record AtualizacaoDisponivel(string Versao, UpdateInfo Info);

public static class Atualizacoes
{
    // TROCA pelo teu repositório (tem de ser público)
    private const string Repositorio = "https://github.com/Azevedo183/App-Gestao-GDRC";

    private static readonly UpdateManager Gestor = new(new GithubSource(Repositorio, string.Empty, false));

    /// <summary>False quando a app corre a partir do Visual Studio (não instalada): aí não há atualizações.</summary>
    public static bool Instalada => Gestor.IsInstalled;

    public static string VersaoAtual() =>
        Gestor.CurrentVersion?.ToString() ?? "desenvolvimento (não instalada)";

    /// <summary>Devolve a versão nova, ou null se já está na mais recente.</summary>
    public static async Task<AtualizacaoDisponivel?> ProcurarAsync()
    {
        if (!Gestor.IsInstalled) return null;

        var info = await Gestor.CheckForUpdatesAsync();
        return info is null
            ? null
            : new AtualizacaoDisponivel(info.TargetFullRelease.Version.ToString(), info);
    }

    public static async Task InstalarAsync(AtualizacaoDisponivel atualizacao, Action<int>? progresso = null)
    {
        await Gestor.DownloadUpdatesAsync(atualizacao.Info, progresso);

        // O reinício da app não passa pelo OnExit, por isso a cópia é feita aqui.
        Copias.FazerCopia("antes-de-atualizar-app");

        Gestor.ApplyUpdatesAndRestart(atualizacao.Info.TargetFullRelease);
    }
}