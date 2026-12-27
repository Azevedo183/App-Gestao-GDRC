using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using Gdrc.Core;
using Microsoft.EntityFrameworkCore;

namespace Gdrc.Desktop.ViewModels;

public partial class FechoBarFormViewModel : ObservableObject, IFormularioDialogo
{
    private readonly int[]? _ids;

    public string Titulo { get; }
    public string TextoBotao { get; }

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

    /// <param name="ids">Os movimentos do fecho (dinheiro, MB WAY, outros), para o editar. Sem eles, regista um novo.</param>
    public FechoBarFormViewModel(int[]? ids = null)
    {
        _ids = ids;
        Titulo = ids is null ? "Fecho de bar" : "Editar fecho de bar";
        TextoBotao = ids is null ? "Registar fecho de bar" : "Guardar alterações";

        using var db = App.AbrirDb();
        var todas = db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome).ToList();
        var bares = todas.Where(c => c.Nome.Contains("Bar", StringComparison.OrdinalIgnoreCase)).ToList();

        // No registo só as contas do bar; na edição todas, para não perder a conta do fecho
        foreach (var c in ids is null && bares.Count > 0 ? bares : todas)
            Contas.Add(new ContaOpcao(c.Id, c.Nome));
        ContaSelecionada = Contas.FirstOrDefault();

        if (ids is not null)
        {
            var partes = db.Movimentos.AsNoTracking().Where(m => ids.Contains(m.Id)).ToList();
            var primeiro = partes.First();

            Data = primeiro.Data.ToDateTime(TimeOnly.MinValue);
            ContaSelecionada = Contas.FirstOrDefault(c => c.Id == primeiro.ContaId) ?? ContaSelecionada;
            Dinheiro = Texto(partes.Where(m => m.Meio is null or MeioPagamento.Dinheiro).Sum(m => m.Valor));
            MbWay = Texto(partes.Where(m => m.Meio == MeioPagamento.MbWay).Sum(m => m.Valor));
            Outros = Texto(partes.Where(m => m.Meio is not (null or MeioPagamento.Dinheiro or MeioPagamento.MbWay))
                .Sum(m => m.Valor));
            Observacoes = partes.Select(m => m.Observacoes).FirstOrDefault(o => !string.IsNullOrEmpty(o)) ?? "";
        }
    }

    private static string Texto(decimal v) => v == 0 ? "" : v.ToString("0.##", CultureInfo.CurrentCulture);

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
        var atuais = _ids ?? Array.Empty<int>();
        using var db = App.AbrirDb();

        // Já existe outro fecho desta conta neste dia? (sem contar com os movimentos que estou a editar)
        var contaId = ContaSelecionada.Id;
        var jaExiste = db.Movimentos.Any(m =>
            m.Tipo == TipoMovimento.Bar && m.ContaId == contaId && m.Data == data && !atuais.Contains(m.Id));
        if (jaExiste)
        {
            var resposta = MessageBox.Show(
                "Já existe um fecho desta conta neste dia. Guardar mesmo assim?",
                "Fecho duplicado", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (resposta != MessageBoxResult.Yes)
            {
                Erro = "Fecho não guardado.";
                return false;
            }
        }

        // Na edição, os movimentos antigos do fecho são substituídos pelos novos
        if (_ids is not null)
            db.Movimentos.RemoveRange(db.Movimentos.Where(m => atuais.Contains(m.Id)).ToList());

        // Um movimento por forma de pagamento: a lista da Tesouraria junta-os num só fecho
        foreach (var (meio, valor) in partes)
        {
            db.Movimentos.Add(new Movimento
            {
                ContaId = contaId,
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