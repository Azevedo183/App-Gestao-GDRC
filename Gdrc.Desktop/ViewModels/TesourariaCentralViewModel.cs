using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gdrc.Core;
using Gdrc.Data;
using Microsoft.EntityFrameworkCore;

namespace Gdrc.Desktop.ViewModels;

public record ContaSaldo(string Nome, string Saldo, bool Negativo);

public partial class TesourariaCentralViewModel : ObservableObject
{
    private readonly Action<string> _navegar;

    [ObservableProperty] private string _saldoTotal = "";
    [ObservableProperty] private string _despesasMes = "";
    [ObservableProperty] private string _mesAtual = "";
    [ObservableProperty] private string _ultimoFecho = "—";
    [ObservableProperty] private string _ultimoFechoData = "Sem fechos registados";

    public ObservableCollection<ContaSaldo> Contas { get; } = new();

    public TesourariaCentralViewModel(Action<string> navegar)
    {
        _navegar = navegar;
        Atualizar();
    }

    private void Atualizar()
    {
        using var db = App.AbrirDb();
        var movimentos = db.Movimentos.AsNoTracking().ToList();

        Contas.Clear();
        decimal total = 0;
        foreach (var c in db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome))
        {
            var saldo = c.SaldoInicial + movimentos.Where(m => m.ContaId == c.Id).Sum(m => m.Valor);
            total += saldo;
            Contas.Add(new ContaSaldo(c.Nome, saldo.ToString("C2"), saldo < 0));
        }
        SaldoTotal = total.ToString("C2");

        var hoje = DateTime.Today;
        MesAtual = hoje.ToString("MMMM 'de' yyyy");
        var despesas = movimentos
            .Where(m => m.Tipo == TipoMovimento.Despesa && m.Data.Year == hoje.Year && m.Data.Month == hoje.Month)
            .Sum(m => -m.Valor);
        DespesasMes = despesas.ToString("C2");

        if (ConsultasSocios.UltimoFechoBar(db) is { } fecho)
        {
            UltimoFecho = fecho.Total.ToString("C2");
            UltimoFechoData = $"Fecho de {fecho.Data:dd/MM/yyyy}";
        }
    }

    [RelayCommand]
    private void IrPara(string destino) => _navegar(destino);
}