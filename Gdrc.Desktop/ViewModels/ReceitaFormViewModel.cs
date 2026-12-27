using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using Gdrc.Core;
using Microsoft.EntityFrameworkCore;

namespace Gdrc.Desktop.ViewModels;

public partial class ReceitaFormViewModel : ObservableObject, IFormularioDialogo
{
    private readonly int? _id;

    public string Titulo { get; }
    public string TextoBotao { get; }

    [ObservableProperty] private DateTime? _data = DateTime.Today;
    [ObservableProperty] private string _valor = "";
    [ObservableProperty] private ContaOpcao? _contaSelecionada;
    [ObservableProperty] private string _descricao = "";
    [ObservableProperty] private string _erro = "";

    public ObservableCollection<ContaOpcao> Contas { get; } = new();

    public ReceitaFormViewModel(int? movimentoId = null)
    {
        _id = movimentoId;
        Titulo = movimentoId is null ? "Registar receita" : "Editar receita";
        TextoBotao = movimentoId is null ? "Registar receita" : "Guardar alterações";

        using var db = App.AbrirDb();
        foreach (var c in db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome))
            Contas.Add(new ContaOpcao(c.Id, c.Nome));
        ContaSelecionada = Contas.FirstOrDefault(c => c.Nome.Contains("Caixa", StringComparison.OrdinalIgnoreCase))
                           ?? Contas.FirstOrDefault();

        if (movimentoId is int id)
        {
            var m = db.Movimentos.AsNoTracking().First(x => x.Id == id && x.Tipo == TipoMovimento.Receita);
            Data = m.Data.ToDateTime(TimeOnly.MinValue);
            Valor = m.Valor.ToString("0.##", CultureInfo.CurrentCulture);
            ContaSelecionada = Contas.FirstOrDefault(c => c.Id == m.ContaId) ?? ContaSelecionada;
            Descricao = m.Descricao;
        }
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
        var data = DateOnly.FromDateTime(Data.Value);

        if (_id is int id)
        {
            var m = db.Movimentos.First(x => x.Id == id && x.Tipo == TipoMovimento.Receita);

            if (m.NumeroRecibo is not null)
            {
                var resposta = MessageBox.Show(
                    $"Esta receita já tem o recibo nº {m.AnoRecibo}/{m.NumeroRecibo:0000}.\n\n" +
                    "Se alterares os dados, o recibo passa a mostrá-los quando for reimpresso. Continuar?",
                    "Recibo já emitido", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (resposta != MessageBoxResult.Yes)
                {
                    Erro = "Alteração cancelada.";
                    return false;
                }
            }

            m.ContaId = ContaSelecionada.Id;
            m.Data = data;
            m.Valor = valor;
            m.Descricao = Descricao.Trim();
        }
        else
        {
            db.Movimentos.Add(new Movimento
            {
                ContaId = ContaSelecionada.Id,
                Data = data,
                Tipo = TipoMovimento.Receita,
                Valor = valor,
                Descricao = Descricao.Trim()
            });
        }

        db.SaveChanges();
        return true;
    }
}