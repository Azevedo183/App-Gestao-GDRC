using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Gdrc.Core;
using Gdrc.Data;

namespace Gdrc.Desktop.ViewModels;

public record SocioLinha(int Numero, string Nome, string Estado,
    decimal Devido, decimal Pago, decimal Divida, string Situacao);

public partial class SociosViewModel : ObservableObject
{
    private List<SocioPosicao> _todos = new();

    [ObservableProperty] private bool _apenasAtivos = true;
    [ObservableProperty] private string _pesquisa = "";
    [ObservableProperty] private string _resumo = "";

    public ObservableCollection<SocioLinha> Socios { get; } = new();

    public SociosViewModel()
    {
        try
        {
            using var db = App.AbrirDb();
            _todos = ConsultasSocios.Posicoes(db, DateTime.Today.Year);
        }
        catch (InvalidOperationException ex)
        {
            Resumo = ex.Message;
            return;
        }
        Filtrar();
    }

    partial void OnApenasAtivosChanged(bool value) => Filtrar();
    partial void OnPesquisaChanged(string value) => Filtrar();

    private void Filtrar()
    {
        Socios.Clear();
        var linhas = _todos
            .Where(p => !ApenasAtivos || p.Socio.Estado == EstadoSocio.Ativo)
            .Where(p => Pesquisa == "" ||
                        p.Socio.Nome.Contains(Pesquisa, StringComparison.CurrentCultureIgnoreCase));

        foreach (var p in linhas)
            Socios.Add(new SocioLinha(p.Socio.Numero, p.Socio.Nome, p.Socio.Estado.ToString(),
                p.Posicao.Devido, p.Posicao.Pago, p.Posicao.Divida, Texto(p.Posicao.Situacao)));

        var divida = Socios.Where(s => s.Divida > 0).Sum(s => s.Divida);
        Resumo = $"{Socios.Count} sócios · dívida total {divida:C2}";
    }

    private static string Texto(SituacaoQuotas s) => s switch
    {
        SituacaoQuotas.EmDia => "Em dia",
        SituacaoQuotas.EmDivida => "Em dívida",
        SituacaoQuotas.Credito => "Adiantado",
        _ => "—"
    };
}