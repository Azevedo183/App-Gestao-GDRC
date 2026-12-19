using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gdrc.Core;
using Gdrc.Data;

namespace Gdrc.Desktop.ViewModels;

public record SocioLinha(int Id, int Numero, string Nome, string Estado, string Cartao,
    decimal Devido, decimal Pago, decimal Divida, string Situacao);

public partial class SociosViewModel : ObservableObject
{
    private readonly Action<int> _abrirFicha;
    private List<SocioPosicao> _todos = new();

    [ObservableProperty] private bool _apenasAtivos = true;
    [ObservableProperty] private bool _semCartao;
    [ObservableProperty] private string _pesquisa = "";
    [ObservableProperty] private string _resumo = "";
    [ObservableProperty] private SocioLinha? _selecionado;

    public ObservableCollection<SocioLinha> Socios { get; } = new();

    public SociosViewModel(Action<int> abrirFicha)
    {
        _abrirFicha = abrirFicha;
        Carregar();
    }

    partial void OnApenasAtivosChanged(bool value) => Filtrar();
    partial void OnSemCartaoChanged(bool value) => Filtrar();
    partial void OnPesquisaChanged(string value) => Filtrar();

    private void Carregar()
    {
        try
        {
            using var db = App.AbrirDb();
            _todos = ConsultasSocios.Posicoes(db, DateTime.Today.Year);
        }
        catch (InvalidOperationException ex)
        {
            _todos = new();
            Socios.Clear();
            Resumo = ex.Message + " Define-o em Configurações.";
            return;
        }
        Filtrar();
    }

    private void Filtrar()
    {
        Socios.Clear();
        var termo = Textos.Normalizar(Pesquisa.Trim());

        var linhas = _todos
            .Where(p => !ApenasAtivos || p.Socio.Estado == EstadoSocio.Ativo)
            .Where(p => !SemCartao || p.Socio.Cartao == EstadoCartao.Pendente)
            .Where(p => termo == "" ||
                        Textos.Normalizar(p.Socio.Nome).Contains(termo) ||
                        p.Socio.Numero.ToString() == termo);

        foreach (var p in linhas)
            Socios.Add(new SocioLinha(p.Socio.Id, p.Socio.Numero, p.Socio.Nome, p.Socio.Estado.ToString(),
                p.Socio.Cartao == EstadoCartao.Entregue ? "Entregue" : "Pendente",
                p.Posicao.Devido, p.Posicao.Pago, p.Posicao.Divida, Textos.Situacao(p.Posicao.Situacao)));

        var divida = Socios.Where(s => s.Divida > 0).Sum(s => s.Divida);
        Resumo = $"{Socios.Count} sócios · dívida total {divida:C2}";
    }

    private async Task MostrarEAtualizarAsync(IFormularioDialogo form)
    {
        if (await Dialogos.MostrarAsync(form)) Carregar();
    }

    [RelayCommand]
    private Task NovoAsync() => MostrarEAtualizarAsync(new SocioFormViewModel());

    [RelayCommand]
    private void VerFicha(SocioLinha? linha)
    {
        if (linha is not null) _abrirFicha(linha.Id);
    }

    [RelayCommand]
    private Task EditarAsync(SocioLinha? linha) =>
        linha is null ? Task.CompletedTask : MostrarEAtualizarAsync(new SocioFormViewModel(linha.Id));

    [RelayCommand]
    private Task RegistarQuotaAsync(SocioLinha? linha) =>
        linha is null ? Task.CompletedTask : MostrarEAtualizarAsync(new QuotaFormViewModel(linha.Id));

    [RelayCommand]
    private void AlternarCartao(SocioLinha? linha)
    {
        if (linha is null) return;
        using (var db = App.AbrirDb())
        {
            var s = db.Socios.First(x => x.Id == linha.Id);
            s.Cartao = s.Cartao == EstadoCartao.Entregue ? EstadoCartao.Pendente : EstadoCartao.Entregue;
            db.SaveChanges();
        }
        Carregar();
    }
}