using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gdrc.Core;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Gdrc.Desktop.ViewModels;

public record FechoLinha(DateOnly Data, string Conta, decimal Dinheiro, decimal MbWay,
    decimal Outros, decimal Total, string? Observacoes, int[] Ids);

public partial class BarViewModel : ObservableObject
{
    [ObservableProperty] private DateTime? _data = DateTime.Today;
    [ObservableProperty] private ContaOpcao? _contaSelecionada;

    [ObservableProperty][NotifyPropertyChangedFor(nameof(Total))] private string _dinheiro = "";
    [ObservableProperty][NotifyPropertyChangedFor(nameof(Total))] private string _mbWay = "";
    [ObservableProperty][NotifyPropertyChangedFor(nameof(Total))] private string _outros = "";

    [ObservableProperty] private string _observacoes = "";
    [ObservableProperty] private string _erro = "";
    [ObservableProperty] private string _mensagem = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AnularCommand))]
    private FechoLinha? _selecionado;

    public string Total => (Num(Dinheiro) + Num(MbWay) + Num(Outros)).ToString("C2");

    public ObservableCollection<ContaOpcao> Contas { get; } = new();
    public ObservableCollection<FechoLinha> Fechos { get; } = new();

    public BarViewModel()
    {
        using (var db = App.AbrirDb())
        {
            foreach (var c in db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome))
                Contas.Add(new ContaOpcao(c.Id, c.Nome));
        }
        // Sugere a conta do bar, se existir
        ContaSelecionada = Contas.FirstOrDefault(c => c.Nome.Contains("Bar", StringComparison.OrdinalIgnoreCase))
                           ?? Contas.FirstOrDefault();
        CarregarFechos();
    }

    private static decimal Num(string s) =>
        decimal.TryParse(s, NumberStyles.Number, CultureInfo.CurrentCulture, out var v) ? v : 0m;

    private static bool Valido(string s) =>
        string.IsNullOrWhiteSpace(s) ||
        (decimal.TryParse(s, NumberStyles.Number, CultureInfo.CurrentCulture, out var v) && v >= 0);

    [RelayCommand]
    private void Registar()
    {
        Erro = "";
        Mensagem = "";

        if (Data is null)
        {
            Erro = "Indica a data do fecho.";
            return;
        }
        if (ContaSelecionada is null)
        {
            Erro = "Escolhe a conta do bar (se não houver contas, cria-as em Configurações).";
            return;
        }
        if (!Valido(Dinheiro) || !Valido(MbWay) || !Valido(Outros))
        {
            Erro = "Há valores inválidos (usa números, por exemplo 340,50).";
            return;
        }

        var partes = new (MeioPagamento Meio, decimal Valor)[]
            {
                (MeioPagamento.Dinheiro, Num(Dinheiro)),
                (MeioPagamento.MbWay, Num(MbWay)),
                (MeioPagamento.Outro, Num(Outros))
            }
            .Where(p => p.Valor > 0)
            .ToList();

        if (partes.Count == 0)
        {
            Erro = "Indica pelo menos um valor maior que zero.";
            return;
        }

        var data = DateOnly.FromDateTime(Data.Value);
        using var db = App.AbrirDb();

        var jaExiste = db.Movimentos.Any(m =>
            m.Tipo == TipoMovimento.Bar && m.ContaId == ContaSelecionada.Id && m.Data == data);
        if (jaExiste)
        {
            var resposta = MessageBox.Show(
                "Já existe um fecho desta conta neste dia. Registar mesmo assim?",
                "Fecho duplicado", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (resposta != MessageBoxResult.Yes) return;
        }

        foreach (var (meio, valor) in partes)
        {
            db.Movimentos.Add(new Movimento
            {
                ContaId = ContaSelecionada.Id,
                Data = data,
                Tipo = TipoMovimento.Bar,
                Valor = valor,
                Descricao = $"Fecho de bar — {data:dd/MM/yyyy}",
                Meio = meio,
                Observacoes = string.IsNullOrWhiteSpace(Observacoes) ? null : Observacoes.Trim()
            });
        }
        db.SaveChanges();

        Mensagem = $"Fecho registado: {partes.Sum(p => p.Valor):C2}.";
        Dinheiro = "";
        MbWay = "";
        Outros = "";
        Observacoes = "";
        Data = DateTime.Today;
        CarregarFechos();
    }

    private bool TemSelecao() => Selecionado is not null;

    [RelayCommand(CanExecute = nameof(TemSelecao))]
    private void Anular()
    {
        if (Selecionado is null) return;

        var resposta = MessageBox.Show(
            $"Anular o fecho de {Selecionado.Total:C2} ({Selecionado.Conta}, {Selecionado.Data:dd/MM/yyyy})?\n\nO registo é apagado de forma definitiva.",
            "Anular fecho", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (resposta != MessageBoxResult.Yes) return;

        using var db = App.AbrirDb();
        var ids = Selecionado.Ids;
        var movimentos = db.Movimentos.Where(m => ids.Contains(m.Id) && m.Tipo == TipoMovimento.Bar).ToList();
        db.Movimentos.RemoveRange(movimentos);
        db.SaveChanges();

        CarregarFechos();
    }

    /// <summary>Junta os movimentos do mesmo dia e conta num só fecho.</summary>
    private void CarregarFechos()
    {
        Fechos.Clear();
        using var db = App.AbrirDb();
        var movimentos = db.Movimentos.AsNoTracking()
            .Include(m => m.Conta)
            .Where(m => m.Tipo == TipoMovimento.Bar)
            .ToList();

        var fechos = movimentos
            .GroupBy(m => (m.Data, m.ContaId))
            .Select(g => new FechoLinha(
                g.Key.Data,
                g.First().Conta.Nome,
                g.Where(m => m.Meio is null or MeioPagamento.Dinheiro).Sum(m => m.Valor),
                g.Where(m => m.Meio == MeioPagamento.MbWay).Sum(m => m.Valor),
                g.Where(m => m.Meio is not (null or MeioPagamento.Dinheiro or MeioPagamento.MbWay)).Sum(m => m.Valor),
                g.Sum(m => m.Valor),
                g.Select(m => m.Observacoes).FirstOrDefault(o => !string.IsNullOrEmpty(o)),
                g.Select(m => m.Id).ToArray()))
            .OrderByDescending(f => f.Data).ThenBy(f => f.Conta)
            .Take(60);

        foreach (var f in fechos) Fechos.Add(f);
    }
}