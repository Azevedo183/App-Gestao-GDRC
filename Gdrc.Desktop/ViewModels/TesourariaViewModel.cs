using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gdrc.Core;
using Microsoft.EntityFrameworkCore;

namespace Gdrc.Desktop.ViewModels;

public record MovimentoLinha(DateOnly Data, string Tipo, string Descricao, string Contas,
    decimal Valor, int[] Ids);

public partial class TesourariaViewModel : ObservableObject
{
    // ---- Receita ----
    [ObservableProperty] private DateTime? _receitaData = DateTime.Today;
    [ObservableProperty] private string _receitaValor = "";
    [ObservableProperty] private string _receitaDescricao = "";
    [ObservableProperty] private ContaOpcao? _receitaConta;
    [ObservableProperty] private string _receitaErro = "";
    [ObservableProperty] private string _receitaMensagem = "";

    // ---- Transferência ----
    [ObservableProperty] private DateTime? _transfData = DateTime.Today;
    [ObservableProperty] private string _transfValor = "";
    [ObservableProperty] private string _transfDescricao = "Depósito";
    [ObservableProperty] private ContaOpcao? _transfOrigem;
    [ObservableProperty] private ContaOpcao? _transfDestino;
    [ObservableProperty] private string _transfErro = "";
    [ObservableProperty] private string _transfMensagem = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AnularCommand))]
    private MovimentoLinha? _selecionado;

    public ObservableCollection<ContaOpcao> Contas { get; } = new();
    public ObservableCollection<MovimentoLinha> Historico { get; } = new();

    public TesourariaViewModel()
    {
        using (var db = App.AbrirDb())
        {
            foreach (var c in db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome))
                Contas.Add(new ContaOpcao(c.Id, c.Nome));
        }

        // Sugestões habituais: depósito do bar no banco
        ReceitaConta = Contas.FirstOrDefault(c => c.Nome.Contains("Caixa", StringComparison.OrdinalIgnoreCase))
                       ?? Contas.FirstOrDefault();
        TransfOrigem = Contas.FirstOrDefault(c => c.Nome.Contains("Bar", StringComparison.OrdinalIgnoreCase));
        TransfDestino = Contas.FirstOrDefault(c => c.Nome.Contains("Banco", StringComparison.OrdinalIgnoreCase));

        CarregarHistorico();
    }

    [RelayCommand]
    private void RegistarReceita()
    {
        ReceitaErro = "";
        ReceitaMensagem = "";

        if (ReceitaData is null) { ReceitaErro = "Indica a data da receita."; return; }
        if (string.IsNullOrWhiteSpace(ReceitaDescricao)) { ReceitaErro = "Indica a descrição da receita."; return; }
        if (!decimal.TryParse(ReceitaValor, NumberStyles.Number, CultureInfo.CurrentCulture, out var valor) || valor <= 0)
        {
            ReceitaErro = "Valor inválido.";
            return;
        }
        if (ReceitaConta is null) { ReceitaErro = "Escolhe a conta onde o dinheiro entrou."; return; }

        using var db = App.AbrirDb();
        db.Movimentos.Add(new Movimento
        {
            ContaId = ReceitaConta.Id,
            Data = DateOnly.FromDateTime(ReceitaData.Value),
            Tipo = TipoMovimento.Receita,
            Valor = valor,
            Descricao = ReceitaDescricao.Trim()
        });
        db.SaveChanges();

        ReceitaMensagem = $"Receita registada: {valor:C2}.";
        ReceitaDescricao = "";
        ReceitaValor = "";
        CarregarHistorico();
    }

    [RelayCommand]
    private void RegistarTransferencia()
    {
        TransfErro = "";
        TransfMensagem = "";

        if (TransfData is null) { TransfErro = "Indica a data da transferência."; return; }
        if (!decimal.TryParse(TransfValor, NumberStyles.Number, CultureInfo.CurrentCulture, out var valor) || valor <= 0)
        {
            TransfErro = "Valor inválido.";
            return;
        }
        if (TransfOrigem is null || TransfDestino is null)
        {
            TransfErro = "Escolhe a conta de origem e a de destino.";
            return;
        }
        if (TransfOrigem.Id == TransfDestino.Id)
        {
            TransfErro = "A origem e o destino têm de ser contas diferentes.";
            return;
        }

        var data = DateOnly.FromDateTime(TransfData.Value);
        var descricao = string.IsNullOrWhiteSpace(TransfDescricao) ? "Transferência" : TransfDescricao.Trim();
        var par = Guid.NewGuid();   // liga as duas pernas da transferência

        using var db = App.AbrirDb();
        db.Movimentos.AddRange(
            new Movimento
            {
                ContaId = TransfOrigem.Id,
                Data = data,
                Tipo = TipoMovimento.Transferencia,
                Valor = -valor,
                Descricao = descricao,
                TransferenciaId = par
            },
            new Movimento
            {
                ContaId = TransfDestino.Id,
                Data = data,
                Tipo = TipoMovimento.Transferencia,
                Valor = valor,
                Descricao = descricao,
                TransferenciaId = par
            });
        db.SaveChanges();

        TransfMensagem = $"Transferência registada: {valor:C2} de {TransfOrigem.Nome} para {TransfDestino.Nome}.";
        TransfValor = "";
        CarregarHistorico();
    }

    private bool TemSelecao() => Selecionado is not null;

    [RelayCommand(CanExecute = nameof(TemSelecao))]
    private void Anular()
    {
        if (Selecionado is null) return;

        var resposta = MessageBox.Show(
            $"Anular \"{Selecionado.Descricao}\" ({Selecionado.Valor:C2}, {Selecionado.Contas})?\n\n" +
            (Selecionado.Tipo == "Transferência" ? "Apaga as duas linhas da transferência. " : "") +
            "O registo é apagado de forma definitiva.",
            "Anular movimento", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (resposta != MessageBoxResult.Yes) return;

        using var db = App.AbrirDb();
        var ids = Selecionado.Ids;
        var movimentos = db.Movimentos
            .Where(m => ids.Contains(m.Id) &&
                        (m.Tipo == TipoMovimento.Receita || m.Tipo == TipoMovimento.Transferencia))
            .ToList();
        db.Movimentos.RemoveRange(movimentos);
        db.SaveChanges();

        CarregarHistorico();
    }

    private void CarregarHistorico()
    {
        Historico.Clear();
        using var db = App.AbrirDb();
        var lista = db.Movimentos.AsNoTracking().Include(m => m.Conta)
            .Where(m => m.Tipo == TipoMovimento.Receita || m.Tipo == TipoMovimento.Transferencia)
            .ToList();

        var linhas = new List<MovimentoLinha>();

        foreach (var m in lista.Where(m => m.Tipo == TipoMovimento.Receita))
            linhas.Add(new MovimentoLinha(m.Data, "Receita", m.Descricao, m.Conta.Nome, m.Valor, new[] { m.Id }));

        // Cada transferência aparece numa só linha: "origem → destino"
        foreach (var g in lista.Where(m => m.Tipo == TipoMovimento.Transferencia && m.TransferenciaId != null)
                               .GroupBy(m => m.TransferenciaId))
        {
            var saida = g.FirstOrDefault(m => m.Valor < 0);
            var entrada = g.FirstOrDefault(m => m.Valor > 0);
            linhas.Add(new MovimentoLinha(
                g.First().Data, "Transferência", g.First().Descricao,
                $"{saida?.Conta.Nome} → {entrada?.Conta.Nome}",
                entrada?.Valor ?? 0, g.Select(m => m.Id).ToArray()));
        }

        foreach (var l in linhas.OrderByDescending(l => l.Data).ThenByDescending(l => l.Ids.Max()).Take(100))
            Historico.Add(l);
    }
}