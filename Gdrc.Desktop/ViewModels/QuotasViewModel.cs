using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gdrc.Core;
using Gdrc.Data;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Gdrc.Desktop.ViewModels;

public record ContaOpcao(int Id, string Nome);

public record PagamentoLinha(int Id, DateOnly Data, int NumeroSocio, string Nome,
    decimal Valor, string Conta, string? Observacoes);

public partial class QuotasViewModel : ObservableObject
{
    [ObservableProperty] private string _numeroSocio = "";
    [ObservableProperty] private string _infoSocio = "";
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
    public ObservableCollection<PagamentoLinha> Pagamentos { get; } = new();

    public QuotasViewModel()
    {
        using (var db = App.AbrirDb())
        {
            foreach (var c in db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome))
                Contas.Add(new ContaOpcao(c.Id, c.Nome));
        }
        ContaSelecionada = Contas.FirstOrDefault();
        CarregarPagamentos();
    }

    /// <summary>Ao escrever o nº de sócio, mostra o nome e a situação e sugere o valor.</summary>
    partial void OnNumeroSocioChanged(string value)
    {
        InfoSocio = "";
        if (!int.TryParse(value, out var numero)) return;

        using var db = App.AbrirDb();
        var socio = db.Socios.AsNoTracking().FirstOrDefault(s => s.Numero == numero);
        if (socio is null)
        {
            InfoSocio = "Sócio não encontrado.";
            return;
        }

        try
        {
            var p = ConsultasSocios.Posicoes(db, DateTime.Today.Year)
                .First(x => x.Socio.Id == socio.Id).Posicao;
            InfoSocio = $"{socio.Nome} — {Descrever(p)}";
            Valor = p.Divida > 0 ? p.Divida.ToString("0.##") : "";
        }
        catch (InvalidOperationException)   // quotas ainda não definidas
        {
            InfoSocio = socio.Nome;
        }
    }

    private static string Descrever(PosicaoQuotas p) => p.Situacao switch
    {
        SituacaoQuotas.EmDivida => $"em dívida {p.Divida:C2}",
        SituacaoQuotas.Credito => $"com {-p.Divida:C2} adiantados",
        SituacaoQuotas.EmDia => "em dia",
        _ => "sem quota a pagar (inativo)"
    };

    [RelayCommand]
    private void Registar()
    {
        Erro = "";
        Mensagem = "";

        if (!int.TryParse(NumeroSocio, out var numero))
        {
            Erro = "Indica o número de sócio.";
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
        var socio = db.Socios.FirstOrDefault(s => s.Numero == numero);
        if (socio is null)
        {
            Erro = $"Não existe o sócio nº {numero}.";
            return;
        }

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
        NumeroSocio = "";
        Valor = "";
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