using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gdrc.Core;
using Gdrc.Data;
using Microsoft.EntityFrameworkCore;

namespace Gdrc.Desktop.ViewModels;

public record ContaOpcao(int Id, string Nome);

public record SocioOpcao(int Id, int Numero, string Nome)
{
    public override string ToString() => $"{Numero} — {Nome}";
}

public record PagamentoLinha(int Id, DateOnly Data, int NumeroSocio, string Nome,
    decimal Valor, string Conta, string? Observacoes);

public partial class QuotasViewModel : ObservableObject
{
    private readonly List<SocioOpcao> _socios;

    // Pesquisa de sócio
    [ObservableProperty] private string _pesquisa = "";
    [ObservableProperty] private SocioOpcao? _socioEscolhido;
    [ObservableProperty] private SocioOpcao? _resultadoSelecionado;
    [ObservableProperty] private bool _mostrarResultados;
    [ObservableProperty] private string _infoSocio = "";

    // Pagamento
    [ObservableProperty] private DateTime? _data = DateTime.Today;
    [ObservableProperty] private string _valor = "";
    [ObservableProperty] private string _anoReferencia = DateTime.Today.Year.ToString();
    [ObservableProperty] private ContaOpcao? _contaSelecionada;
    [ObservableProperty] private MeioPagamento _meio = MeioPagamento.Dinheiro;
    [ObservableProperty] private string _observacoes = "";
    [ObservableProperty] private string _erro = "";
    [ObservableProperty] private string _mensagem = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AnularCommand))]
    private PagamentoLinha? _selecionado;

    public MeioPagamento[] Meios { get; } = Enum.GetValues<MeioPagamento>();
    public ObservableCollection<ContaOpcao> Contas { get; } = new();
    public ObservableCollection<SocioOpcao> Resultados { get; } = new();
    public ObservableCollection<PagamentoLinha> Pagamentos { get; } = new();

    public QuotasViewModel()
    {
        using (var db = App.AbrirDb())
        {
            foreach (var c in db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome))
                Contas.Add(new ContaOpcao(c.Id, c.Nome));

            _socios = db.Socios.AsNoTracking().ToList()
                .OrderBy(s => s.Numero)
                .Select(s => new SocioOpcao(s.Id, s.Numero, s.Nome))
                .ToList();
        }
        ContaSelecionada = Contas.FirstOrDefault(c => c.Nome.Contains("Bar", StringComparison.OrdinalIgnoreCase))
                           ?? Contas.FirstOrDefault();
        CarregarPagamentos();
    }

    // ---------- pesquisa ----------

    partial void OnPesquisaChanged(string value)
    {
        if (SocioEscolhido is not null)
        {
            if (value == SocioEscolhido.ToString()) return;   // é o texto do próprio sócio escolhido
            SocioEscolhido = null;                            // começou a escrever outra pesquisa
            InfoSocio = "";
        }

        Resultados.Clear();
        var termo = Textos.Normalizar(value.Trim());
        if (termo != "")
        {
            var encontrados = _socios
                .Where(s => Textos.Normalizar(s.Nome).Contains(termo) || s.Numero.ToString() == termo)
                .Take(8);
            foreach (var s in encontrados) Resultados.Add(s);
        }
        MostrarResultados = Resultados.Count > 0;
    }

    partial void OnResultadoSelecionadoChanged(SocioOpcao? value)
    {
        if (value is not null) Escolher(value);
    }

    private void Escolher(SocioOpcao socio)
    {
        SocioEscolhido = socio;
        Pesquisa = socio.ToString();
        Resultados.Clear();
        MostrarResultados = false;
        ResultadoSelecionado = null;

        // Mostra a situação e sugere o valor em dívida
        using var db = App.AbrirDb();
        try
        {
            var p = ConsultasSocios.Posicoes(db, DateTime.Today.Year)
                .First(x => x.Socio.Id == socio.Id).Posicao;
            InfoSocio = $"{socio.Nome} — {Textos.Descrever(p)}";
            Valor = p.Divida > 0 ? p.Divida.ToString("0.##") : "";
        }
        catch (InvalidOperationException)   // quotas ainda não definidas
        {
            InfoSocio = socio.Nome;
        }
    }

    [RelayCommand]
    private void LimparSocio()
    {
        SocioEscolhido = null;
        Pesquisa = "";
        InfoSocio = "";
        Valor = "";
    }

    /// <summary>Enter: sem sócio escolhido escolhe o primeiro resultado; com sócio, regista.</summary>
    [RelayCommand]
    private void Enter()
    {
        if (SocioEscolhido is null)
        {
            if (Resultados.Count > 0) Escolher(Resultados[0]);
            return;
        }
        Registar();
    }

    // ---------- registar / anular ----------

    [RelayCommand]
    private void Registar()
    {
        Erro = "";
        Mensagem = "";

        if (SocioEscolhido is null)
        {
            Erro = "Escolhe primeiro o sócio (escreve o nome ou o número).";
            return;
        }
        if (!decimal.TryParse(Valor, NumberStyles.Number, CultureInfo.CurrentCulture, out var valor) || valor <= 0)
        {
            Erro = "Valor inválido.";
            return;
        }
        if (Data is null)
        {
            Erro = "Indica a data do pagamento.";
            return;
        }
        if (ContaSelecionada is null)
        {
            Erro = "Escolhe a conta onde o dinheiro entrou (se não houver contas, cria-as em Configurações).";
            return;
        }
        int? ano = int.TryParse(AnoReferencia, out var a) ? a : null;

        using var db = App.AbrirDb();
        var socio = db.Socios.First(s => s.Id == SocioEscolhido.Id);

        db.Movimentos.Add(new Movimento
        {
            ContaId = ContaSelecionada.Id,
            Data = DateOnly.FromDateTime(Data.Value),
            Tipo = TipoMovimento.Quota,
            Valor = valor,
            Descricao = ano is null ? $"Quota — {socio.Nome}" : $"Quota {ano} — {socio.Nome}",
            Meio = Meio,
            SocioId = socio.Id,
            AnoQuota = ano,
            Observacoes = string.IsNullOrWhiteSpace(Observacoes) ? null : Observacoes.Trim()
        });
        db.SaveChanges();

        Mensagem = $"Registado: {valor:C2} de {socio.Nome}.";
        LimparSocio();
        Observacoes = "";
        CarregarPagamentos();
    }

    private bool TemSelecao() => Selecionado is not null;

    [RelayCommand(CanExecute = nameof(TemSelecao))]
    private void Anular()
    {
        if (Selecionado is null) return;

        var resposta = MessageBox.Show(
            $"Anular o pagamento de {Selecionado.Valor:C2} de {Selecionado.Nome} ({Selecionado.Data:dd/MM/yyyy})?\n\nO registo é apagado de forma definitiva.",
            "Anular pagamento", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (resposta != MessageBoxResult.Yes) return;

        using var db = App.AbrirDb();
        var m = db.Movimentos.Find(Selecionado.Id);
        if (m is { Tipo: TipoMovimento.Quota })
        {
            db.Movimentos.Remove(m);
            db.SaveChanges();
        }
        CarregarPagamentos();
    }

    private void CarregarPagamentos()
    {
        Pagamentos.Clear();
        using var db = App.AbrirDb();
        var lista = db.Movimentos.AsNoTracking()
            .Include(m => m.Socio).Include(m => m.Conta)
            .Where(m => m.Tipo == TipoMovimento.Quota)
            .ToList()
            .OrderByDescending(m => m.Data).ThenByDescending(m => m.Id)
            .Take(100);

        foreach (var m in lista)
            Pagamentos.Add(new PagamentoLinha(m.Id, m.Data, m.Socio?.Numero ?? 0, m.Socio?.Nome ?? "",
                m.Valor, m.Conta.Nome, m.Observacoes));
    }
}