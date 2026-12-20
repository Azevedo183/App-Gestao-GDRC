using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Gdrc.Desktop.ViewModels;

/// <summary>Página provisória para as secções que ainda não existem.</summary>
public record EmBreveViewModel(string Titulo);

public partial class MainViewModel : ObservableObject
{
    [ObservableProperty] private object? _paginaAtual;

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
            "Relatorios" => new RelatoriosViewModel(),

            // Tesouraria
            "Bar" => new BarViewModel(),
            "Despesas" => new DespesasViewModel(),
            "Movimentos" => new TesourariaViewModel(),   // receitas e transferências

            "Configuracoes" => new DefinicoesViewModel(),
            _ => new EmBreveViewModel(destino)
        };
    }

    public void AbrirFicha(int socioId) =>
        PaginaAtual = new FichaSocioViewModel(socioId, () => Navegar("Socios"));
}