using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gdrc.Core;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Gdrc.Desktop.ViewModels;

public record DespesaLinha(int Id, DateOnly Data, string Capa, int? Numero, string Descricao,
    string Fornecedor, decimal Valor, string Conta);

public partial class DespesasViewModel : ObservableObject
{
    [ObservableProperty] private DateTime? _data = DateTime.Today;
    [ObservableProperty] private string _descricao = "";
    [ObservableProperty] private string _fornecedorNome = "";
    [ObservableProperty] private string _valor = "";
    [ObservableProperty] private CapaArquivo _capa = CapaArquivo.Grupo;
    [ObservableProperty] private string _numero = "";
    [ObservableProperty] private ContaOpcao? _contaSelecionada;
    [ObservableProperty] private string _observacoes = "";
    [ObservableProperty] private string _erro = "";
    [ObservableProperty] private string _mensagem = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AnularCommand))]
    private DespesaLinha? _selecionado;

    public CapaArquivo[] Capas { get; } = Enum.GetValues<CapaArquivo>();
    public ObservableCollection<ContaOpcao> Contas { get; } = new();
    public ObservableCollection<string> Fornecedores { get; } = new();
    public ObservableCollection<DespesaLinha> Despesas { get; } = new();

    public DespesasViewModel()
    {
        using (var db = App.AbrirDb())
        {
            foreach (var c in db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome))
                Contas.Add(new ContaOpcao(c.Id, c.Nome));
        }
        ContaSelecionada = Contas.FirstOrDefault(c => c.Nome.Contains("Caixa", StringComparison.OrdinalIgnoreCase))
                           ?? Contas.FirstOrDefault();

        CarregarFornecedores();
        SugerirNumero();
        CarregarDespesas();
    }

    // Ao mudar de capa, sugere o próximo número dessa capa.
    partial void OnCapaChanged(CapaArquivo value) => SugerirNumero();

    private void SugerirNumero()
    {
        using var db = App.AbrirDb();
        var capa = Capa;
        var maximo = db.Movimentos.Where(m => m.Capa == capa).Select(m => m.NumeroArquivo).Max() ?? 0;
        Numero = (maximo + 1).ToString();
    }

    private void CarregarFornecedores()
    {
        Fornecedores.Clear();
        using var db = App.AbrirDb();
        foreach (var f in db.Fornecedores.AsNoTracking().ToList().OrderBy(f => f.Nome))
            Fornecedores.Add(f.Nome);
    }

    [RelayCommand]
    private void Registar()
    {
        Erro = "";
        Mensagem = "";

        if (Data is null) { Erro = "Indica a data da despesa."; return; }
        if (string.IsNullOrWhiteSpace(Descricao)) { Erro = "Indica a descrição da despesa."; return; }
        if (!decimal.TryParse(Valor, NumberStyles.Number, CultureInfo.CurrentCulture, out var valor) || valor <= 0)
        {
            Erro = "Valor inválido.";
            return;
        }
        if (ContaSelecionada is null)
        {
            Erro = "Escolhe a conta que pagou (se não houver contas, cria-as em Configurações).";
            return;
        }
        if (!int.TryParse(Numero, out var numero) || numero <= 0)
        {
            Erro = "Indica o número da fatura na capa.";
            return;
        }

        using var db = App.AbrirDb();

        // O número tem de ser único dentro de cada capa.
        var capa = Capa;
        var repetida = db.Movimentos.FirstOrDefault(m => m.Capa == capa && m.NumeroArquivo == numero);
        if (repetida is not null)
        {
            Erro = $"Já existe a fatura nº {numero} na capa {capa}: {repetida.Descricao}.";
            return;
        }

        // Fornecedor: usa o existente (sem distinguir maiúsculas) ou cria um novo.
        Fornecedor? fornecedor = null;
        var nome = FornecedorNome.Trim();
        if (nome != "")
        {
            fornecedor = db.Fornecedores.FirstOrDefault(f => f.Nome.ToLower() == nome.ToLower());
            if (fornecedor is null)
            {
                fornecedor = new Fornecedor { Nome = nome };
                db.Fornecedores.Add(fornecedor);
            }
        }

        db.Movimentos.Add(new Movimento
        {
            ContaId = ContaSelecionada.Id,
            Data = DateOnly.FromDateTime(Data.Value),
            Tipo = TipoMovimento.Despesa,
            Valor = -valor,                       // saída: negativo
            Descricao = Descricao.Trim(),
            Capa = capa,
            NumeroArquivo = numero,
            Fornecedor = fornecedor,
            Observacoes = string.IsNullOrWhiteSpace(Observacoes) ? null : Observacoes.Trim()
        });
        db.SaveChanges();

        Mensagem = $"Despesa registada: {valor:C2} (fatura nº {numero}, capa {capa}).";
        Descricao = "";
        Valor = "";
        FornecedorNome = "";
        Observacoes = "";
        CarregarFornecedores();
        SugerirNumero();
        CarregarDespesas();
    }

    private bool TemSelecao() => Selecionado is not null;

    [RelayCommand(CanExecute = nameof(TemSelecao))]
    private void Anular()
    {
        if (Selecionado is null) return;

        var resposta = MessageBox.Show(
            $"Anular a despesa \"{Selecionado.Descricao}\" ({-Selecionado.Valor:C2})?\n\nO registo é apagado de forma definitiva.",
            "Anular despesa", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (resposta != MessageBoxResult.Yes) return;

        using var db = App.AbrirDb();
        var m = db.Movimentos.Find(Selecionado.Id);
        if (m is { Tipo: TipoMovimento.Despesa })
        {
            db.Movimentos.Remove(m);
            db.SaveChanges();
        }
        SugerirNumero();
        CarregarDespesas();
    }

    private void CarregarDespesas()
    {
        Despesas.Clear();
        using var db = App.AbrirDb();
        var lista = db.Movimentos.AsNoTracking()
            .Include(m => m.Conta).Include(m => m.Fornecedor)
            .Where(m => m.Tipo == TipoMovimento.Despesa)
            .ToList()
            .OrderByDescending(m => m.Data).ThenByDescending(m => m.Id)
            .Take(100);

        foreach (var m in lista)
            Despesas.Add(new DespesaLinha(m.Id, m.Data, m.Capa?.ToString() ?? "", m.NumeroArquivo,
                m.Descricao, m.Fornecedor?.Nome ?? "", -m.Valor, m.Conta.Nome));
    }
}