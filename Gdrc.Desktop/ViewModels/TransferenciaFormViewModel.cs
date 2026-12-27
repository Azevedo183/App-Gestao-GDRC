using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Gdrc.Core;
using Microsoft.EntityFrameworkCore;

namespace Gdrc.Desktop.ViewModels;

public record ContaComSaldo(int Id, string Nome, decimal Saldo)
{
    public string Rotulo => $"{Nome} ({Saldo:C2})";
}

public partial class TransferenciaFormViewModel : ObservableObject, IFormularioDialogo
{
    private readonly int[]? _ids;

    public string Titulo { get; }
    public string TextoBotao { get; }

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

    /// <param name="ids">Os dois movimentos da transferência, para a editar. Sem eles, regista uma nova.</param>
    public TransferenciaFormViewModel(int[]? ids = null)
    {
        _ids = ids;
        Titulo = ids is null ? "Transferência entre contas" : "Editar transferência";
        TextoBotao = ids is null ? "Efetuar transferência" : "Guardar alterações";

        using var db = App.AbrirDb();
        var movimentos = db.Movimentos.AsNoTracking().ToList();
        foreach (var c in db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome))
        {
            var saldo = c.SaldoInicial + movimentos.Where(m => m.ContaId == c.Id).Sum(m => m.Valor);
            Contas.Add(new ContaComSaldo(c.Id, c.Nome, saldo));
        }

        if (ids is null)
        {
            // Sugestão habitual: depositar o bar no banco
            Origem = Contas.FirstOrDefault(c => c.Nome.Contains("Bar", StringComparison.OrdinalIgnoreCase));
            Destino = Contas.FirstOrDefault(c => c.Nome.Contains("Banco", StringComparison.OrdinalIgnoreCase));
        }
        else
        {
            var pernas = movimentos.Where(m => ids.Contains(m.Id)).ToList();
            var saida = pernas.First(m => m.Valor < 0);
            var entrada = pernas.First(m => m.Valor > 0);

            Data = entrada.Data.ToDateTime(TimeOnly.MinValue);
            Valor = entrada.Valor.ToString("0.##", CultureInfo.CurrentCulture);
            Descricao = entrada.Descricao;
            Origem = Contas.FirstOrDefault(c => c.Id == saida.ContaId);
            Destino = Contas.FirstOrDefault(c => c.Id == entrada.ContaId);
        }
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

        using var db = App.AbrirDb();

        if (_ids is not null)
        {
            var ids = _ids;
            var pernas = db.Movimentos.Where(m => ids.Contains(m.Id)).ToList();
            var saida = pernas.First(m => m.Valor < 0);
            var entrada = pernas.First(m => m.Valor > 0);

            saida.ContaId = Origem.Id;
            saida.Data = data;
            saida.Valor = -valor;
            saida.Descricao = descricao;

            entrada.ContaId = Destino.Id;
            entrada.Data = data;
            entrada.Valor = valor;
            entrada.Descricao = descricao;
        }
        else
        {
            var par = Guid.NewGuid();   // liga as duas pernas da transferência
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
        }

        db.SaveChanges();
        return true;
    }
}