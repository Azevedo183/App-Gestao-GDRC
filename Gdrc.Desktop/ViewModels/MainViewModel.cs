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

            // Páginas centrais
            "Secretaria" => new SecretariaCentralViewModel(Navegar, AbrirFicha),
            "Tesouraria" => new TesourariaCentralViewModel(Navegar),

            // Secretaria
            "Socios" => new SociosViewModel(AbrirFicha),
            "Quotas" => new QuotasViewModel(),

            // Tesouraria
            "Bar" => new BarViewModel(),
            "Despesas" => new DespesasViewModel(),
            "Movimentos" => new TesourariaViewModel(),   // receitas e transferências

            "Relatorios" => new RelatoriosViewModel(),
            "Configuracoes" => new DefinicoesViewModel(),
            _ => new EmBreveViewModel(destino)
        };
        MarcarMenu(destino);
    }

    public void AbrirFicha(int socioId)
    {
        PaginaAtual = new FichaSocioViewModel(socioId, () => Navegar("Socios"));
        MarcarMenu("Secretaria");
    }

    /// <summary>Destaca na barra lateral a secção a que a página atual pertence.</summary>
    private void MarcarMenu(string destino)
    {
        var seccao = destino switch
        {
            "Secretaria" or "Socios" or "Quotas" => "Secretaria",
            "Tesouraria" or "Bar" or "Despesas" or "Movimentos" => "Tesouraria",
            _ => destino
        };
        foreach (var item in Menu) item.Ativo = item.Destino == seccao;
    }
}