using CommunityToolkit.Mvvm.ComponentModel;
using DocumentFormat.OpenXml.Wordprocessing;
using Gdrc.Core;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.Globalization;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Gdrc.Desktop.ViewModels;

public partial class DespesaFormViewModel : ObservableObject, IFormularioDialogo
{
    [ObservableProperty] private DateTime? _data = DateTime.Today;
    [ObservableProperty] private string _valor = "";
    [ObservableProperty] private ContaOpcao? _contaSelecionada;
    [ObservableProperty] private string _fornecedorNome = "";
    [ObservableProperty] private CapaArquivo _capa = CapaArquivo.Grupo;
    [ObservableProperty] private string _numero = "";
    [ObservableProperty] private string _descricao = "";
    [ObservableProperty] private string _observacoes = "";
    [ObservableProperty] private string _erro = "";

    public CapaArquivo[] Capas { get; } = Enum.GetValues<CapaArquivo>();
    public ObservableCollection<ContaOpcao> Contas { get; } = new();
    public ObservableCollection<string> Fornecedores { get; } = new();

    public DespesaFormViewModel()
    {
        using var db = App.AbrirDb();
        foreach (var c in db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome))
            Contas.Add(new ContaOpcao(c.Id, c.Nome));
        ContaSelecionada = Contas.FirstOrDefault(c => c.Nome.Contains("Caixa", StringComparison.OrdinalIgnoreCase))
                           ?? Contas.FirstOrDefault();

        foreach (var f in db.Fornecedores.AsNoTracking().ToList().OrderBy(f => f.Nome))
            Fornecedores.Add(f.Nome);

        SugerirNumero();
    }

    // Ao mudar de capa sugere o número seguinte dessa capa (cada capa tem a sua numeração).
    partial void OnCapaChanged(CapaArquivo value) => SugerirNumero();
    partial void OnDataChanged(DateTime? value) => SugerirNumero();
    private void SugerirNumero()
    {
        var ano = (Data ?? DateTime.Today).Year;
        var capa = Capa;
        using var db = App.AbrirDb();
        var maximo = db.Movimentos
            .Where(m => m.Capa == capa && m.AnoArquivo == ano)
            .Select(m => m.NumeroArquivo)
            .Max() ?? 0;
        Numero = (maximo + 1).ToString();
    }

    public bool TentarGuardar()
    {
        Erro = "";

        if (Data is null) { Erro = "Indica a data da despesa."; return false; }
        if (string.IsNullOrWhiteSpace(Descricao)) { Erro = "Indica a descrição da despesa."; return false; }
        if (!decimal.TryParse(Valor, NumberStyles.Number, CultureInfo.CurrentCulture, out var valor) || valor <= 0)
        {
            Erro = "Valor inválido.";
            return false;
        }
        if (ContaSelecionada is null) { Erro = "Escolhe a conta que pagou."; return false; }
        if (!int.TryParse(Numero, out var numero) || numero <= 0)
        {
            Erro = "Indica o número da fatura na capa.";
            return false;
        }

        using var db = App.AbrirDb();

        // O número tem de ser único dentro de cada capa.
        // O número tem de ser único dentro de cada capa e de cada ano.
        var capa = Capa;
        var ano = Data.Value.Year;
        var repetida = db.Movimentos.FirstOrDefault(m =>
            m.Capa == capa && m.AnoArquivo == ano && m.NumeroArquivo == numero);
        if (repetida is not null)
        {
            Erro = $"Já existe a fatura nº {numero} de {ano} na capa {capa}: {repetida.Descricao}.";
            return false;
        }

        // Fornecedor: usa o existente (sem distinguir maiúsculas) ou cria um novo.
        Fornecedor? fornecedor = null;
        var nome = FornecedorNome.Trim();
        if (nome != "")
        {
            fornecedor = db.Fornecedores.FirstOrDefault(f => f.Nome.ToLower() == nome.ToLower());
            if (fornecedor is null)
            {
                fornecedor = new Fornecedor { Nome = nome };
                db.Fornecedores.Add(fornecedor);
            }
        }

        db.Movimentos.Add(new Movimento
        {
            ContaId = ContaSelecionada.Id,
            Data = DateOnly.FromDateTime(Data.Value),
            Tipo = TipoMovimento.Despesa,
            Valor = -valor,                       // saída: negativo
            Descricao = Descricao.Trim(),
            Capa = capa,
            NumeroArquivo = numero,
            AnoArquivo = ano,
            Fornecedor = fornecedor,
            Observacoes = string.IsNullOrWhiteSpace(Observacoes) ? null : Observacoes.Trim()
        });
        db.SaveChanges();
        return true;
    }
}