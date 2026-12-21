using CommunityToolkit.Mvvm.ComponentModel;
using Gdrc.Core;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Gdrc.Desktop.ViewModels;

public partial class FechoBarFormViewModel : ObservableObject, IFormularioDialogo
{
    [ObservableProperty] private DateTime? _data = DateTime.Today;
    [ObservableProperty] private ContaOpcao? _contaSelecionada;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Total))]
    private string _dinheiro = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Total))]
    private string _mbWay = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Total))]
    private string _outros = "";

    [ObservableProperty] private string _observacoes = "";
    [ObservableProperty] private string _erro = "";

    public ObservableCollection<ContaOpcao> Contas { get; } = new();

    public string Total => (Num(Dinheiro) + Num(MbWay) + Num(Outros)).ToString("C2");

    public FechoBarFormViewModel()
    {
        using var db = App.AbrirDb();
        var todas = db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome).ToList();
        var bares = todas.Where(c => c.Nome.Contains("Bar", StringComparison.OrdinalIgnoreCase)).ToList();

        // Só as contas do bar; se não houver nenhuma com "Bar" no nome, mostra todas.
        foreach (var c in bares.Count > 0 ? bares : todas)
            Contas.Add(new ContaOpcao(c.Id, c.Nome));
        ContaSelecionada = Contas.FirstOrDefault();
    }

    private static decimal Num(string s) =>
        decimal.TryParse(s, NumberStyles.Number, CultureInfo.CurrentCulture, out var v) ? v : 0m;

    private static bool Valido(string s) =>
        string.IsNullOrWhiteSpace(s) ||
        (decimal.TryParse(s, NumberStyles.Number, CultureInfo.CurrentCulture, out var v) && v >= 0);

    public bool TentarGuardar()
    {
        Erro = "";

        if (Data is null) { Erro = "Indica a data do fecho."; return false; }
        if (ContaSelecionada is null)
        {
            Erro = "Escolhe a conta do bar (se não houver contas, cria-as em Configurações).";
            return false;
        }
        if (!Valido(Dinheiro) || !Valido(MbWay) || !Valido(Outros))
        {
            Erro = "Há valores inválidos (usa números, por exemplo 340,50).";
            return false;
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
            return false;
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
            if (resposta != MessageBoxResult.Yes)
            {
                Erro = "Fecho não registado.";
                return false;
            }
        }

        // Um movimento por forma de pagamento: a lista da Tesouraria junta-os num só fecho.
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
        return true;
    }
}