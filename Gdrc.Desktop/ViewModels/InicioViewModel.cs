using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gdrc.Core;
using Gdrc.Data;

namespace Gdrc.Desktop.ViewModels;

public partial class InicioViewModel : ObservableObject
{
    private readonly Action<string> _navegar;

    [ObservableProperty] private int _sociosAtivos;
    [ObservableProperty] private int _sociosTotal;
    [ObservableProperty] private int _quotasEmAtraso;
    [ObservableProperty] private string _ultimoFecho = "—";
    [ObservableProperty] private string _ultimoFechoData = "Sem fechos registados";
    [ObservableProperty] private string _aviso = "";

    public string Hoje => DateTime.Today.ToString("dddd, d 'de' MMMM 'de' yyyy");

    public InicioViewModel(Action<string> navegar)
    {
        _navegar = navegar;
        Atualizar();
    }

    [RelayCommand]
    private void IrPara(string destino) => _navegar(destino);

    private void Atualizar()
    {
        try
        {
            using var db = App.AbrirDb();

            var posicoes = ConsultasSocios.Posicoes(db, DateTime.Today.Year);
            SociosTotal = posicoes.Count;
            SociosAtivos = posicoes.Count(p => p.Socio.Estado == EstadoSocio.Ativo);
            QuotasEmAtraso = posicoes.Count(p => p.Posicao.Situacao == SituacaoQuotas.EmDivida);

            if (ConsultasSocios.UltimoFechoBar(db) is { } fecho)
            {
                UltimoFecho = fecho.Total.ToString("C2");
                UltimoFechoData = $"Fecho de {fecho.Data:dd/MM/yyyy}";
            }
        }
        catch (InvalidOperationException ex)   // por ex.: ainda não há quotas definidas
        {
            Aviso = ex.Message;
        }
    }
}