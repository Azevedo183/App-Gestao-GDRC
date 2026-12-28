using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Markup;
using Gdrc.Data;
using Microsoft.EntityFrameworkCore;
using Gdrc.Desktop.Servicos;
using Velopack;

namespace Gdrc.Desktop;

public partial class App : Application
{
    public App()
    {
        // Tem de ser a primeira coisa a correr: durante a instalação, a atualização ou a
        // desinstalação o Velopack termina ou reinicia a app neste ponto.
        VelopackApp.Build().Run();
    }

    private static async Task VerificarAtualizacaoAoArrancarAsync()
    {
        try
        {
            var nova = await Atualizacoes.ProcurarAsync();
            if (nova is null) return;

            var resposta = MessageBox.Show(
                $"Há uma nova versão da aplicação ({nova.Versao}).\n\n" +
                "Atualizar agora? A app reinicia e os dados ficam como estão " +
                "(a app guarda antes uma cópia de segurança).",
                "Atualização disponível", MessageBoxButton.YesNo, MessageBoxImage.Information);

            if (resposta == MessageBoxResult.Yes)
                await Atualizacoes.InstalarAsync(nova);
        }
        catch
        {
            // Sem internet ou GitHub indisponível: ignora em silêncio e a app arranca normalmente.
        }
    }

    // Os dados ficam fora da pasta de instalação: atualizar a app não mexe neles.
    public static string PastaDados { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GdrCepoes");

    public static string CaminhoDb => Path.Combine(PastaDados, "gdrc.db");
    public static string PastaRelatorios { get; } = Path.Combine(PastaDados, "Relatorios");


    public static GdrcDbContext AbrirDb()
    {
        Directory.CreateDirectory(PastaDados);
        var opcoes = new DbContextOptionsBuilder<GdrcDbContext>()
            .UseSqlite($"Data Source={CaminhoDb}")
            .Options;
        return new GdrcDbContext(opcoes);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        // Datas e euros em português (1 234,56 €)
        var pt = new CultureInfo("pt-PT");
        CultureInfo.CurrentCulture = pt;
        CultureInfo.CurrentUICulture = pt;
        CultureInfo.DefaultThreadCurrentCulture = pt;
        CultureInfo.DefaultThreadCurrentUICulture = pt;
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(pt.IetfLanguageTag)));

        try
        {
            var jaExistia = File.Exists(CaminhoDb);
            using var db = AbrirDb();

            // Antes de atualizar a estrutura da base de dados, guarda uma cópia do que existe.
            if (jaExistia && db.Database.GetPendingMigrations().Any())
                Copias.FazerCopia("antes-de-atualizar");

            db.Database.Migrate();   // cria/atualiza a base de dados no arranque
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Erro ao abrir a base de dados",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        Sincronizador.AoArrancar();
        base.OnStartup(e);   // abre a MainWindow
        _ = VerificarAtualizacaoAoArrancarAsync();

    }
    protected override void OnExit(ExitEventArgs e)
    {
        // Uma cópia por dia, ao fechar a app. Nunca deve impedir o fecho.
        try
        {
            if (!Copias.TemCopiaDeHoje()) Copias.FazerCopia();
        }
        catch
        {
        }
        Sincronizador.AoFechar();
        base.OnExit(e);
    }

}