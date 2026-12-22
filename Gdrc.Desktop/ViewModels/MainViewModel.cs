using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gdrc.Desktop.Servicos;
using MaterialDesignThemes.Wpf;

namespace Gdrc.Desktop.ViewModels;

/// <summary>Página provisória para as secções que ainda não existem.</summary>
public record EmBreveViewModel(string Titulo);

public partial class ItemMenu : ObservableObject
{
    public ItemMenu(string titulo, string destino, PackIconKind icone)
    {
        Titulo = titulo;
        Destino = destino;
        Icone = icone;
    }

    public string Titulo { get; }
    public string Destino { get; }
    public PackIconKind Icone { get; }

    [ObservableProperty] private bool _ativo;
}

public partial class MainViewModel : ObservableObject
{
    [ObservableProperty] private object? _paginaAtual;

    public ObservableCollection<ItemMenu> Menu { get; } = new()
    {
        new("Início", "Inicio", PackIconKind.ViewDashboardOutline),
        new("Secretaria", "Secretaria", PackIconKind.AccountGroupOutline),
        new("Tesouraria", "Tesouraria", PackIconKind.BankOutline),
        new("Relatórios", "Relatorios", PackIconKind.FileChartOutline),
        new("Configurações", "Configuracoes", PackIconKind.CogOutline)
    };

    public string Versao { get; } =
        Atualizacoes.Instalada ? "Versão " + Atualizacoes.VersaoAtual() : "Versão de desenvolvimento";

    public MainViewModel() => Navegar("Inicio");

    [RelayCommand]
    public void Navegar(string destino)
    {
        PaginaAtual = destino switch
        {
            "Inicio" => new InicioViewModel(Navegar),
            "Secretaria" or "Socios" => new SociosViewModel(AbrirFicha, Navegar),
            "Tesouraria" => new TesourariaCentralViewModel(Navegar),
            "Relatorios" => new RelatoriosViewModel(),
            "Configuracoes" => new DefinicoesViewModel(),
            _ => new EmBreveViewModel(destino)
        };
        MarcarMenu(destino);
    }

    public void AbrirFicha(int socioId)
    {
        PaginaAtual = new FichaSocioViewModel(socioId, () => Navegar("Secretaria"));
        MarcarMenu("Secretaria");
    }

    /// <summary>Destaca na barra lateral a secção a que a página atual pertence.</summary>
    private void MarcarMenu(string destino)
    {
        var seccao = destino == "Socios" ? "Secretaria" : destino;
        foreach (var item in Menu) item.Ativo = item.Destino == seccao;
    }
}