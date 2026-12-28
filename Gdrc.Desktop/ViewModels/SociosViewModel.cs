using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gdrc.Core;
using Gdrc.Data;
using Gdrc.Desktop.Relatorios;
using Microsoft.Win32;

namespace Gdrc.Desktop.ViewModels;

public record SocioLinha(int Id, int Numero, string Nome, string Estado, string Cartao,
    decimal Devido, decimal Pago, decimal Divida, string Situacao,
    string EstadoPill = "neutral", string CartaoPill = "neutral", string SituacaoPill = "neutral",
    string Modalidade = "Anual")
{
    public string ModalidadePill => Modalidade == "Mensal" ? "active" : "neutral";
}
public partial class SociosViewModel : ObservableObject
{
    private readonly Action<string> _navegar;
    private List<SocioPosicao> _todos = new();

    // Filtros
    [ObservableProperty] private string _pesquisa = "";
    [ObservableProperty] private bool _apenasAtivos;
    [ObservableProperty] private bool _comDivida;
    [ObservableProperty] private bool _semCartao;

    // Indicadores
    [ObservableProperty] private int _sociosAtivos;
    [ObservableProperty] private string _textoAtivos = "";
    [ObservableProperty] private int _quotasEmAtraso;
    [ObservableProperty] private string _textoAtraso = "";
    [ObservableProperty] private int _cartoesPorEntregar;

    // Estado do ecrã
    [ObservableProperty] private string _contagem = "";
    [ObservableProperty] private string _mensagem = "";
    [ObservableProperty] private bool _semResultados;
    [ObservableProperty] private SocioLinha? _selecionado;

    public ObservableCollection<SocioLinha> Socios { get; } = new();

    public SociosViewModel(Action<string> navegar, string? filtroInicial = null)
    {
        _navegar = navegar;
        switch (filtroInicial)
        {
            case "divida":
                _comDivida = true;
                break;
            case "semcartao":
                _semCartao = true;
                break;
        }
        Carregar();
    }   

    partial void OnPesquisaChanged(string value) => Filtrar();
    partial void OnApenasAtivosChanged(bool value) => Filtrar();
    partial void OnComDividaChanged(bool value) => Filtrar();
    partial void OnSemCartaoChanged(bool value) => Filtrar();

    private void Carregar()
    {
        Mensagem = "";
        try
        {
            using var db = App.AbrirDb();
            _todos = ConsultasSocios.Posicoes(db, DateTime.Today.Year);
        }
        catch (InvalidOperationException ex)   // quotas ainda não definidas
        {
            _todos = new();
            Socios.Clear();
            Contagem = "";
            SemResultados = false;
            Mensagem = ex.Message + " Define-o em Configurações.";
            return;
        }

        var ativos = _todos.Where(p => p.Socio.Estado == EstadoSocio.Ativo).ToList();
        SociosAtivos = ativos.Count;
        TextoAtivos = $"de {_todos.Count} registados • {_todos.Count - ativos.Count} inativos";

        var devedores = _todos.Where(p => p.Posicao.Situacao == SituacaoQuotas.EmDivida).ToList();
        QuotasEmAtraso = devedores.Count;
        TextoAtraso = $"Total em dívida: {devedores.Sum(p => p.Posicao.Divida):C2}";

        CartoesPorEntregar = ativos.Count(p => p.Socio.Cartao == EstadoCartao.Pendente);

        Filtrar();
    }

    private void Filtrar()
    {
        Socios.Clear();
        var pesquisa = Textos.Normalizar(Pesquisa.Trim());

        var linhas = _todos
            .Where(p => !ApenasAtivos || p.Socio.Estado == EstadoSocio.Ativo)
            .Where(p => !ComDivida || p.Posicao.Situacao == SituacaoQuotas.EmDivida)
            .Where(p => !SemCartao || (p.Socio.Estado == EstadoSocio.Ativo && p.Socio.Cartao == EstadoCartao.Pendente))
                       .Where(p => pesquisa == "" ||
                        Textos.Corresponde(p.Socio.Nome, pesquisa) ||
                        p.Socio.Numero.ToString() == pesquisa)
            .ToList();

        foreach (var p in linhas) Socios.Add(ParaLinha(p));

        SemResultados = linhas.Count == 0 && _todos.Count > 0;
        Contagem = $"A mostrar {linhas.Count} de {_todos.Count} sócios";
    }

    private static SocioLinha ParaLinha(SocioPosicao p)
    {
        var ativo = p.Socio.Estado == EstadoSocio.Ativo;

        return new SocioLinha(
            p.Socio.Id, p.Socio.Numero, p.Socio.Nome,
            ativo ? "Ativo" : "Inativo",
            !ativo ? "—" : p.Socio.Cartao == EstadoCartao.Entregue ? "Entregue" : "Pendente",
            p.Posicao.Devido, p.Posicao.Pago, p.Posicao.Divida, Textos.Situacao(p.Posicao.Situacao),
            ativo ? "active" : "neutral",
            !ativo ? "neutral" : p.Socio.Cartao == EstadoCartao.Entregue ? "ok" : "pending",
            p.Posicao.Situacao switch
            {
                SituacaoQuotas.EmDivida => "debt",
                SituacaoQuotas.Credito => "active",
                SituacaoQuotas.EmDia => "ok",
                _ => "neutral"
            },
            p.Modalidade == ModalidadePagamento.Mensal ? "Mensal" : "Anual");
    }
    private async Task MostrarEAtualizarAsync(IFormularioDialogo form)
    {
        if (await Dialogos.MostrarAsync(form)) Carregar();
    }

    // ---------- comandos ----------

    [RelayCommand]
    private void LimparFiltros()
    {
        Pesquisa = "";
        ApenasAtivos = false;
        ComDivida = false;
        SemCartao = false;
    }

    [RelayCommand]
    private Task NovoAsync() => MostrarEAtualizarAsync(new SocioFormViewModel());

    /// <summary>Com um sócio na linha abre já escolhido; sem parâmetro abre com a pesquisa.</summary>
    [RelayCommand]
    private Task RegistarQuotaAsync(SocioLinha? linha) =>
        MostrarEAtualizarAsync(new QuotaFormViewModel(linha?.Id));

    [RelayCommand]
    private Task EditarAsync(SocioLinha? linha) =>
        linha is null ? Task.CompletedTask : MostrarEAtualizarAsync(new SocioFormViewModel(linha.Id));

    [RelayCommand]
    private Task VerFichaAsync(SocioLinha? linha) =>
        linha is null ? Task.CompletedTask : AbrirFichaAsync(linha.Id);

    /// <summary>
    /// Mostra a ficha. "Editar" e "Registar quota" fecham a ficha, abrem o pop-up pedido e,
    /// no fim, a ficha volta a abrir já atualizada.
    /// </summary>
    private async Task AbrirFichaAsync(int socioId)
    {
        while (true)
        {
            var resultado = await Dialogos.MostrarFichaAsync(new FichaSocioViewModel(socioId, Carregar));
            switch (resultado as string)
            {
                case "editar":
                    await Dialogos.MostrarAsync(new SocioFormViewModel(socioId));
                    break;
                case "quota":
                    await Dialogos.MostrarAsync(new QuotaFormViewModel(socioId));
                    break;
                default:
                    Carregar();   // atualiza a lista (cartão alterado, quotas, etc.)
                    return;
            }
        }
    }

    private static bool PodeAlternarCartao(SocioLinha? linha) => linha?.Estado == "Ativo";

    [RelayCommand(CanExecute = nameof(PodeAlternarCartao))]
    private void AlternarCartao(SocioLinha? linha)
    {
        if (!PodeAlternarCartao(linha)) return;

        using (var db = App.AbrirDb())
        {
            var s = db.Socios.First(x => x.Id == linha!.Id);
            s.Cartao = s.Cartao == EstadoCartao.Entregue ? EstadoCartao.Pendente : EstadoCartao.Entregue;
            db.SaveChanges();
        }
        Carregar();
    }

    [RelayCommand]
    private void AbrirRelatorios() => _navegar("Relatorios");

    [RelayCommand]
    private void ExportarExcel()
    {
        try
        {
            using var db = App.AbrirDb();
            var relatorio = Construtores.ListaSocios(db, ApenasAtivos);

            var dialogo = new SaveFileDialog
            {
                FileName = $"{Formato.NomeFicheiro(relatorio.Titulo)} {DateTime.Today:yyyy-MM-dd}",
                DefaultExt = ".xlsx",
                Filter = "Excel (*.xlsx)|*.xlsx"
            };
            if (dialogo.ShowDialog() != true) return;

            ExportadorExcel.Gerar(relatorio, dialogo.FileName);
            Process.Start(new ProcessStartInfo(dialogo.FileName) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Mensagem = "Não foi possível exportar: " + ex.Message;
        }
    }
}