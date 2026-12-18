using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Markup;
using Gdrc.Data;
using Microsoft.EntityFrameworkCore;

namespace Gdrc.Desktop;

public partial class App : Application
{
    // Os dados ficam fora da pasta de instalação: atualizar a app não mexe neles.
    public static string PastaDados { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GdrCepoes");

    public static string CaminhoDb => Path.Combine(PastaDados, "gdrc.db");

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
            using var db = AbrirDb();
            db.Database.Migrate();   // cria/atualiza a base de dados no arranque
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Erro ao abrir a base de dados",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        base.OnStartup(e);   // abre a MainWindow
    }
}