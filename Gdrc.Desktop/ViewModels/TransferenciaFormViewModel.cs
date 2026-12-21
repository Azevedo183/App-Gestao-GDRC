using CommunityToolkit.Mvvm.ComponentModel;
using DocumentFormat.OpenXml.Presentation;
using Gdrc.Core;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.Globalization;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Gdrc.Desktop.ViewModels;

public record ContaComSaldo(int Id, string Nome, decimal Saldo)
{
    public string Rotulo => $"{Nome} ({Saldo:C2})";
}

public partial class TransferenciaFormViewModel : ObservableObject, IFormularioDialogo
{
    [ObservableProperty] private DateTime? _data = DateTime.Today;
    [ObservableProperty] private string _valor = "";
    [ObservableProperty] private string _descricao = "Depósito";
    [ObservableProperty] private string _erro = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Resumo))]
    private ContaComSaldo? _origem;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Resumo))]
    private ContaComSaldo? _destino;

    public ObservableCollection<ContaComSaldo> Contas { get; } = new();

    public string Resumo => Origem is null || Destino is null
        ? "Escolhe a conta de origem e a de destino."
        : $"Sai de {Origem.Nome}  →  Entra em {Destino.Nome}";

    public TransferenciaFormViewModel()
    {
        using var db = App.AbrirDb();
        var movimentos = db.Movimentos.AsNoTracking().ToList();
        foreach (var c in db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome))
        {
            var saldo = c.SaldoInicial + movimentos.Where(m => m.ContaId == c.Id).Sum(m => m.Valor);
            Contas.Add(new ContaComSaldo(c.Id, c.Nome, saldo));
        }

        // Sugestão habitual: depositar o bar no banco
        Origem = Contas.FirstOrDefault(c => c.Nome.Contains("Bar", StringComparison.OrdinalIgnoreCase));
        Destino = Contas.FirstOrDefault(c => c.Nome.Contains("Banco", StringComparison.OrdinalIgnoreCase));
    }

    public bool TentarGuardar()
    {
        Erro = "";

        if (Data is null) { Erro = "Indica a data da transferência."; return false; }
        if (!decimal.TryParse(Valor, NumberStyles.Number, CultureInfo.CurrentCulture, out var valor) || valor <= 0)
        {
            Erro = "Valor inválido.";
            return false;
        }
        if (Origem is null || Destino is null) { Erro = "Escolhe a conta de origem e a de destino."; return false; }
        if (Origem.Id == Destino.Id) { Erro = "A origem e o destino têm de ser contas diferentes."; return false; }

        var data = DateOnly.FromDateTime(Data.Value);
        var descricao = string.IsNullOrWhiteSpace(Descricao) ? "Transferência" : Descricao.Trim();
        var par = Guid.NewGuid();   // liga as duas pernas da transferência

        using var db = App.AbrirDb();
        db.Movimentos.AddRange(
            new Movimento
            {
                ContaId = Origem.Id,
                Data = data,
                Tipo = TipoMovimento.Transferencia,
                Valor = -valor,
                Descricao = descricao,
                TransferenciaId = par
            },
            new Movimento
            {
                ContaId = Destino.Id,
                Data = data,
                Tipo = TipoMovimento.Transferencia,
                Valor = valor,
                Descricao = descricao,
                TransferenciaId = par
            });
        db.SaveChanges();
        return true;
    }
}