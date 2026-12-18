using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gdrc.Core;
using Gdrc.Data;
using MaterialDesignThemes.Wpf;

namespace Gdrc.Desktop.ViewModels;

public record SocioLinha(int Id, int Numero, string Nome, string Estado,
    decimal Devido, decimal Pago, decimal Divida, string Situacao);

public partial class SociosViewModel : ObservableObject
{
    private List<SocioPosicao> _todos = new();

    [ObservableProperty] private bool _apenasAtivos = true;
    [ObservableProperty] private string _pesquisa = "";
    [ObservableProperty] private string _resumo = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EditarCommand))]
    private SocioLinha? _selecionado;

    public ObservableCollection<SocioLinha> Socios { get; } = new();

    public SociosViewModel() => Carregar();

    partial void OnApenasAtivosChanged(bool value) => Filtrar();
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
        var linhas = _todos
            .Where(p => !ApenasAtivos || p.Socio.Estado == EstadoSocio.Ativo)
            .Where(p => Pesquisa == "" ||
                        p.Socio.Nome.Contains(Pesquisa, StringComparison.CurrentCultureIgnoreCase));

        foreach (var p in linhas)
            Socios.Add(new SocioLinha(p.Socio.Id, p.Socio.Numero, p.Socio.Nome, p.Socio.Estado.ToString(),
                p.Posicao.Devido, p.Posicao.Pago, p.Posicao.Divida, Texto(p.Posicao.Situacao)));

        var divida = Socios.Where(s => s.Divida > 0).Sum(s => s.Divida);
        Resumo = $"{Socios.Count} sócios · dívida total {divida:C2}";
    }

    [RelayCommand]
    private Task NovoAsync() => AbrirFormularioAsync(new SocioFormViewModel());

    [RelayCommand(CanExecute = nameof(TemSelecao))]
    private Task EditarAsync() => AbrirFormularioAsync(new SocioFormViewModel(Selecionado!.Id));

    private bool TemSelecao() => Selecionado is not null;

    private async Task AbrirFormularioAsync(SocioFormViewModel form)
    {
        var resultado = await DialogHost.Show(form, "Principal", (object _, DialogClosingEventArgs e) =>
        {
            // Ao carregar em Guardar valida e grava; se falhar, a janela fica aberta com a mensagem.
            if (Equals(e.Parameter, true) && !form.TentarGuardar())
                e.Cancel();
        });

        if (Equals(resultado, true)) Carregar();
    }

    private static string Texto(SituacaoQuotas s) => s switch
    {
        SituacaoQuotas.EmDia => "Em dia",
        SituacaoQuotas.EmDivida => "Em dívida",
        SituacaoQuotas.Credito => "Adiantado",
        _ => "—"
    };
}