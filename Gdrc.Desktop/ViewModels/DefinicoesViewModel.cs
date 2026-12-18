using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gdrc.Core;
using Microsoft.EntityFrameworkCore;

namespace Gdrc.Desktop.ViewModels;

public record QuotaLinha(int Ano, decimal Valor);
public record ContaLinha(string Nome, decimal SaldoInicial, decimal SaldoAtual);

public partial class DefinicoesViewModel : ObservableObject
{
    // Quotas
    [ObservableProperty] private string _novoAno = DateTime.Today.Year.ToString();
    [ObservableProperty] private string _novoValor = "";
    [ObservableProperty] private string _erro = "";
    public ObservableCollection<QuotaLinha> Quotas { get; } = new();

    // Contas
    [ObservableProperty] private string _novaContaNome = "";
    [ObservableProperty] private string _novaContaSaldo = "0";
    [ObservableProperty] private string _erroConta = "";
    public ObservableCollection<ContaLinha> Contas { get; } = new();

    public DefinicoesViewModel()
    {
        CarregarQuotas();
        CarregarContas();
    }

    private void CarregarQuotas()
    {
        Quotas.Clear();
        using var db = App.AbrirDb();
        foreach (var q in db.QuotasAnuais.AsNoTracking().ToList().OrderByDescending(q => q.Ano))
            Quotas.Add(new QuotaLinha(q.Ano, q.Valor));
    }

    private void CarregarContas()
    {
        Contas.Clear();
        using var db = App.AbrirDb();
        var movimentos = db.Movimentos.AsNoTracking().ToList();
        foreach (var c in db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome))
        {
            var saldo = c.SaldoInicial + movimentos.Where(m => m.ContaId == c.Id).Sum(m => m.Valor);
            Contas.Add(new ContaLinha(c.Nome, c.SaldoInicial, saldo));
        }
    }

    [RelayCommand]
    private void Definir()
    {
        Erro = "";
        if (!int.TryParse(NovoAno, out var ano) || ano < 2000 || ano > 2100)
        {
            Erro = "Ano inválido.";
            return;
        }
        if (!decimal.TryParse(NovoValor, NumberStyles.Number, CultureInfo.CurrentCulture, out var valor) || valor <= 0)
        {
            Erro = "Valor inválido (por exemplo 20 ou 12,50).";
            return;
        }

        using var db = App.AbrirDb();
        var quota = db.QuotasAnuais.Find(ano);
        if (quota is null) db.QuotasAnuais.Add(new QuotaAnual { Ano = ano, Valor = valor });
        else quota.Valor = valor;
        db.SaveChanges();

        NovoValor = "";
        CarregarQuotas();
    }

    [RelayCommand]
    private void AdicionarConta()
    {
        ErroConta = "";
        var nome = NovaContaNome.Trim();
        if (nome == "")
        {
            ErroConta = "Indica o nome da conta.";
            return;
        }
        if (!decimal.TryParse(NovaContaSaldo, NumberStyles.Number, CultureInfo.CurrentCulture, out var saldo))
        {
            ErroConta = "Saldo inicial inválido (por exemplo 0 ou 948,54).";
            return;
        }

        using var db = App.AbrirDb();
        if (db.Contas.Any(c => c.Nome.ToLower() == nome.ToLower()))
        {
            ErroConta = "Já existe uma conta com esse nome.";
            return;
        }

        db.Contas.Add(new Conta { Nome = nome, SaldoInicial = saldo });
        db.SaveChanges();

        NovaContaNome = "";
        NovaContaSaldo = "0";
        CarregarContas();
    }
}