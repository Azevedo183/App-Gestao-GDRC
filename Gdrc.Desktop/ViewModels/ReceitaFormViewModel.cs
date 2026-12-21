using CommunityToolkit.Mvvm.ComponentModel;
using Gdrc.Core;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.Globalization;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Gdrc.Desktop.ViewModels;

public partial class ReceitaFormViewModel : ObservableObject, IFormularioDialogo
{
    [ObservableProperty] private DateTime? _data = DateTime.Today;
    [ObservableProperty] private string _valor = "";
    [ObservableProperty] private ContaOpcao? _contaSelecionada;
    [ObservableProperty] private string _descricao = "";
    [ObservableProperty] private string _erro = "";

    public ObservableCollection<ContaOpcao> Contas { get; } = new();

    public ReceitaFormViewModel()
    {
        using var db = App.AbrirDb();
        foreach (var c in db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome))
            Contas.Add(new ContaOpcao(c.Id, c.Nome));
        ContaSelecionada = Contas.FirstOrDefault(c => c.Nome.Contains("Caixa", StringComparison.OrdinalIgnoreCase))
                           ?? Contas.FirstOrDefault();
    }

    public bool TentarGuardar()
    {
        Erro = "";

        if (Data is null) { Erro = "Indica a data da receita."; return false; }
        if (!decimal.TryParse(Valor, NumberStyles.Number, CultureInfo.CurrentCulture, out var valor) || valor <= 0)
        {
            Erro = "Valor inválido.";
            return false;
        }
        if (ContaSelecionada is null) { Erro = "Escolhe a conta onde o dinheiro entrou."; return false; }
        if (string.IsNullOrWhiteSpace(Descricao)) { Erro = "Indica a descrição da receita."; return false; }

        using var db = App.AbrirDb();
        db.Movimentos.Add(new Movimento
        {
            ContaId = ContaSelecionada.Id,
            Data = DateOnly.FromDateTime(Data.Value),
            Tipo = TipoMovimento.Receita,
            Valor = valor,
            Descricao = Descricao.Trim()
        });
        db.SaveChanges();
        return true;
    }
}