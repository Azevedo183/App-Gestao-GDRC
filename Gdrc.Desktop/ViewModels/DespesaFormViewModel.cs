using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Gdrc.Core;
using Microsoft.EntityFrameworkCore;

namespace Gdrc.Desktop.ViewModels;

public partial class DespesaFormViewModel : ObservableObject, IFormularioDialogo
{
    private readonly int? _id;

    public string Titulo { get; }
    public string TextoBotao { get; }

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

    public DespesaFormViewModel(int? movimentoId = null)
    {
        _id = movimentoId;
        Titulo = movimentoId is null ? "Registar despesa" : "Editar despesa";
        TextoBotao = movimentoId is null ? "Registar despesa" : "Guardar alterações";

        using var db = App.AbrirDb();
        foreach (var c in db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome))
            Contas.Add(new ContaOpcao(c.Id, c.Nome));
        ContaSelecionada = Contas.FirstOrDefault(c => c.Nome.Contains("Caixa", StringComparison.OrdinalIgnoreCase))
                           ?? Contas.FirstOrDefault();

        foreach (var f in db.Fornecedores.AsNoTracking().ToList().OrderBy(f => f.Nome))
            Fornecedores.Add(f.Nome);

        if (movimentoId is int id)
        {
            var m = db.Movimentos.AsNoTracking().Include(x => x.Fornecedor)
                .First(x => x.Id == id && x.Tipo == TipoMovimento.Despesa);

            Data = m.Data.ToDateTime(TimeOnly.MinValue);
            Valor = (-m.Valor).ToString("0.##", CultureInfo.CurrentCulture);
            ContaSelecionada = Contas.FirstOrDefault(c => c.Id == m.ContaId) ?? ContaSelecionada;
            FornecedorNome = m.Fornecedor?.Nome ?? "";
            Capa = m.Capa ?? CapaArquivo.Grupo;
            Numero = m.NumeroArquivo?.ToString() ?? "";
            Descricao = m.Descricao;
            Observacoes = m.Observacoes ?? "";
        }
        else
        {
            SugerirNumero();
        }
    }

    // Só no registo novo: mudar a capa ou o ano sugere o número seguinte. Na edição mantém-se o número.
    partial void OnCapaChanged(CapaArquivo value)
    {
        if (_id is null) SugerirNumero();
    }

    partial void OnDataChanged(DateTime? value)
    {
        if (_id is null) SugerirNumero();
    }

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

        // O número tem de ser único dentro de cada capa e de cada ano (sem contar com a própria despesa)
        var capa = Capa;
        var ano = Data.Value.Year;
        var idAtual = _id ?? 0;
        var repetida = db.Movimentos.FirstOrDefault(m =>
            m.Id != idAtual && m.Capa == capa && m.AnoArquivo == ano && m.NumeroArquivo == numero);
        if (repetida is not null)
        {
            Erro = $"Já existe a fatura nº {numero} de {ano} na capa {capa}: {repetida.Descricao}.";
            return false;
        }

        // Fornecedor: usa o existente (sem distinguir maiúsculas) ou cria um novo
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

        var data = DateOnly.FromDateTime(Data.Value);
        var observacoes = string.IsNullOrWhiteSpace(Observacoes) ? null : Observacoes.Trim();

        if (_id is int id)
        {
            var m = db.Movimentos.First(x => x.Id == id && x.Tipo == TipoMovimento.Despesa);
            m.ContaId = ContaSelecionada.Id;
            m.Data = data;
            m.Valor = -valor;                       // saída: negativo
            m.Descricao = Descricao.Trim();
            m.Capa = capa;
            m.NumeroArquivo = numero;
            m.AnoArquivo = ano;
            m.Observacoes = observacoes;
            if (fornecedor is null) m.FornecedorId = null;
            else m.Fornecedor = fornecedor;
        }
        else
        {
            db.Movimentos.Add(new Movimento
            {
                ContaId = ContaSelecionada.Id,
                Data = data,
                Tipo = TipoMovimento.Despesa,
                Valor = -valor,
                Descricao = Descricao.Trim(),
                Capa = capa,
                NumeroArquivo = numero,
                AnoArquivo = ano,
                Fornecedor = fornecedor,
                Observacoes = observacoes
            });
        }

        db.SaveChanges();
        return true;
    }
}