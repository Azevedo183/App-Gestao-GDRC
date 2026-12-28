using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gdrc.Core;
using Gdrc.Data;
using Microsoft.EntityFrameworkCore;
using Gdrc.Desktop.Relatorios;

namespace Gdrc.Desktop.ViewModels;

public record ContaCartao(string Nome, string Saldo, bool Negativo, string Etiqueta, string EtiquetaPill);


/// <summary>CorValor: pos (verde), neg (vermelho) ou neutro (transferências).</summary>
public record MovimentoTes(DateOnly Data, string Tipo, string TipoPill, string Conta, string Descricao,
    string TextoValor, string CorValor, int[] Ids,
    string Capa = "", string CapaPill = "neutral", string NumeroFatura = "", string FaturaOrdem = "")
{
    /// <summary>Só as quotas e as receitas têm recibo.</summary>
    public bool PodeRecibo => Tipo is "Quota" or "Receita";

    /// <summary>Só as despesas têm capa e número de fatura.</summary>
    public bool TemFatura => Capa != "";
}

public partial class TesourariaCentralViewModel : ObservableObject
{

    private const string TodosTipos = "Todos os tipos";
    private const string TodasContas = "Todas as contas";

    private List<MovimentoTes> _todos = new();

    [ObservableProperty] private string _saldoTotal = "";
    [ObservableProperty] private bool _saldoNegativo;
    [ObservableProperty] private string _despesasMes = "";
    [ObservableProperty] private string _textoDespesasMes = "";
    [ObservableProperty] private string _ultimoFecho = "—";
    [ObservableProperty] private string _textoFecho = "Sem fechos registados";

    [ObservableProperty] private string _pesquisa = "";
    [ObservableProperty] private string _tipoFiltro = TodosTipos;
    [ObservableProperty] private string _contaFiltro = TodasContas;
    [ObservableProperty] private string _contagem = "";
    [ObservableProperty] private bool _semMovimentos;

    private const string TodasCapas = "Todas as capas";
    private const string TodosAnos = "Todos os anos";

    [ObservableProperty] private string _capaFiltro = TodasCapas;
    [ObservableProperty] private string _anoFiltro = TodosAnos;

    public string[] Capas { get; } = { TodasCapas, "Grupo", "Bar" };
    public ObservableCollection<string> Anos { get; } = new();

    partial void OnCapaFiltroChanged(string value) => Filtrar();
    partial void OnAnoFiltroChanged(string value) => Filtrar();
    public string[] Tipos { get; } = { TodosTipos, "Quota", "Receita", "Despesa", "Fecho de bar", "Transferência" };
    public ObservableCollection<string> ContasFiltro { get; } = new();
    public ObservableCollection<ContaCartao> Contas { get; } = new();
    public ObservableCollection<MovimentoTes> Movimentos { get; } = new();
    public ObservableCollection<BarraMes> Meses { get; } = new();

    public TesourariaCentralViewModel(Action<string> navegar)
    {
        using (var db = App.AbrirDb())
        {
            ContasFiltro.Add(TodasContas);
            foreach (var c in db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome))
                ContasFiltro.Add(c.Nome);
        }
        Carregar();
    }

    partial void OnPesquisaChanged(string value) => Filtrar();
    partial void OnTipoFiltroChanged(string value) => Filtrar();
    partial void OnContaFiltroChanged(string value) => Filtrar();

    private static string Maiuscula(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];

    private void Carregar()
    {
        var hoje = DateTime.Today;
        var pt = CultureInfo.GetCultureInfo("pt-PT");

        using var db = App.AbrirDb();
        var contas = db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome).ToList();
        var movimentos = db.Movimentos.AsNoTracking()
            .Include(m => m.Conta).Include(m => m.Fornecedor)
            .ToList();

        // ----- Contas -----
        Contas.Clear();
        decimal total = 0;
        foreach (var c in contas)
        {
            var saldo = c.SaldoInicial + movimentos.Where(m => m.ContaId == c.Id).Sum(m => m.Valor);
            total += saldo;
            var (etiqueta, pill) = saldo switch
            {
                < 0 => ("Negativo", "debt"),
                0 => ("A zero", "neutral"),
                _ => ("Positivo", "ok")
            };

            Contas.Add(new ContaCartao(c.Nome, saldo.ToString("C2"), saldo < 0, etiqueta, pill));

        }
        SaldoTotal = total.ToString("C2");
        SaldoNegativo = total < 0;

        // ----- Despesas do mês -----
        var doMes = movimentos
            .Where(m => m.Tipo == TipoMovimento.Despesa && m.Data.Year == hoje.Year && m.Data.Month == hoje.Month)
            .ToList();
        DespesasMes = doMes.Sum(m => -m.Valor).ToString("C2");
        TextoDespesasMes = $"{Maiuscula(hoje.ToString("MMMM yyyy", pt))} • {doMes.Count} registos";

        // ----- Último fecho de bar -----
        var bar = movimentos.Where(m => m.Tipo == TipoMovimento.Bar).ToList();
        if (bar.Count > 0)
        {
            var dia = bar.Max(m => m.Data);
            var doDia = bar.Where(m => m.Data == dia).ToList();
            UltimoFecho = doDia.Sum(m => m.Valor).ToString("C2");
            TextoFecho = $"{dia:dd/MM/yyyy} • {string.Join(", ", doDia.Select(m => m.Conta.Nome).Distinct())}";
        }
        else
        {
            UltimoFecho = "—";
            TextoFecho = "Sem fechos registados";
        }

        // ----- Movimentos (as duas pernas de uma transferência e os vários meios de um fecho viram 1 linha) -----
        var linhas = new List<(int IdMax, MovimentoTes Linha)>();

        foreach (var m in movimentos.Where(m => m.Tipo == TipoMovimento.Quota))
            linhas.Add((m.Id, new MovimentoTes(m.Data, "Quota", "active", m.Conta.Nome, m.Descricao,
                "+" + m.Valor.ToString("C2"), "pos", new[] { m.Id })));

        foreach (var g in bar.GroupBy(m => (m.Data, m.ContaId)))
        {
            var responsavel = g.Select(m => m.Observacoes).FirstOrDefault(o => !string.IsNullOrEmpty(o));
            linhas.Add((g.Max(m => m.Id), new MovimentoTes(g.Key.Data, "Fecho de bar", "pending",
                g.First().Conta.Nome,
                responsavel is null ? "Fecho de caixa" : $"Fecho de caixa — {responsavel}",
                "+" + g.Sum(m => m.Valor).ToString("C2"), "pos", g.Select(m => m.Id).ToArray())));
        }

        foreach (var m in movimentos.Where(m => m.Tipo == TipoMovimento.Receita))
            linhas.Add((m.Id, new MovimentoTes(m.Data, "Receita", "ok", m.Conta.Nome, m.Descricao,
                "+" + m.Valor.ToString("C2"), "pos", new[] { m.Id })));

        foreach (var m in movimentos.Where(m => m.Tipo == TipoMovimento.Despesa))
        {
            var capa = m.Capa?.ToString() ?? "";
            linhas.Add((m.Id, new MovimentoTes(m.Data, "Despesa", "debt", m.Conta.Nome,
                m.Fornecedor is null ? m.Descricao : $"{m.Descricao} · {m.Fornecedor.Nome}",
                "−" + (-m.Valor).ToString("C2"), "neg", new[] { m.Id },
                Capa: capa,
                CapaPill: m.Capa == CapaArquivo.Bar ? "pending" : "active",
                NumeroFatura: m.NumeroArquivo is int n ? $"{n}/{m.AnoArquivo}" : "",
                FaturaOrdem: $"{capa}-{m.AnoArquivo}-{m.NumeroArquivo:0000}")));
        }

        foreach (var g in movimentos.Where(m => m.Tipo == TipoMovimento.Transferencia && m.TransferenciaId != null)
                                    .GroupBy(m => m.TransferenciaId))
        {
            var saida = g.FirstOrDefault(m => m.Valor < 0);
            var entrada = g.FirstOrDefault(m => m.Valor > 0);
            linhas.Add((g.Max(m => m.Id), new MovimentoTes(g.First().Data, "Transferência", "neutral",
                $"{saida?.Conta.Nome} → {entrada?.Conta.Nome}", g.First().Descricao,
                (entrada?.Valor ?? 0).ToString("C2"), "neutro", g.Select(m => m.Id).ToArray())));
        }

        _todos = linhas
            .OrderByDescending(l => l.Linha.Data).ThenByDescending(l => l.IdMax)
            .Select(l => l.Linha)
            .ToList();

        // ----- Gráfico -----
        Meses.Clear();
        foreach (var barra in GraficoMensal.Construir(movimentos, hoje, 12))
            Meses.Add(barra);
        var anoEscolhido = AnoFiltro;
        var anos = _todos.Select(l => l.Data.Year).Distinct().OrderByDescending(a => a)
            .Select(a => a.ToString()).ToList();
        Anos.Clear();
        Anos.Add(TodosAnos);
        foreach (var a in anos) Anos.Add(a);
        AnoFiltro = Anos.Contains(anoEscolhido ?? "") ? anoEscolhido! : TodosAnos;

        Filtrar();
    }

    private void Filtrar()
    {
        Movimentos.Clear();
        var pesquisa = (Pesquisa ?? "").Trim();
        var tipo = TipoFiltro ?? TodosTipos;
        var conta = ContaFiltro ?? TodasContas;
        var capa = CapaFiltro ?? TodasCapas;
        var ano = AnoFiltro ?? TodosAnos;

        var linhas = _todos
            .Where(m => tipo == TodosTipos || m.Tipo == tipo)
            .Where(m => conta == TodasContas || m.Conta.Contains(conta))
            .Where(m => capa == TodasCapas || m.Capa == capa)
            .Where(m => ano == TodosAnos || m.Data.Year.ToString() == ano)
            .Where(m => Textos.Corresponde($"{m.Descricao} {m.Tipo} {m.Conta} {m.Capa} {m.NumeroFatura}", pesquisa))
            .ToList();

        // Com uma capa escolhida, as faturas aparecem pela ordem do arquivo: ano e número
        if (capa != TodasCapas)
            linhas = linhas.OrderBy(m => m.FaturaOrdem).ToList();

        foreach (var l in linhas.Take(400)) Movimentos.Add(l);

        SemMovimentos = linhas.Count == 0;
        Contagem = $"A mostrar {Math.Min(linhas.Count, 400)} de {_todos.Count} movimentos";
    }
    private async Task MostrarEAtualizarAsync(IFormularioDialogo form)
    {
        if (await Dialogos.MostrarAsync(form)) Carregar();
    }

    [RelayCommand]
    private Task NovaReceitaAsync() => MostrarEAtualizarAsync(new ReceitaFormViewModel());

    [RelayCommand]
    private Task TransferenciaAsync() => MostrarEAtualizarAsync(new TransferenciaFormViewModel());

    [RelayCommand]
    private Task FecharBarAsync() => MostrarEAtualizarAsync(new FechoBarFormViewModel());

    [RelayCommand]
    private Task RegistarDespesaAsync() => MostrarEAtualizarAsync(new DespesaFormViewModel());

    [RelayCommand]
    private void Anular(MovimentoTes? linha)
    {
        if (linha is null) return;

        var aviso = linha.Tipo == "Transferência" ? "Apaga as duas linhas da transferência. " : "";
        var resposta = MessageBox.Show(
            $"Anular \"{linha.Descricao}\" ({linha.TextoValor}, {linha.Conta})?\n\n{aviso}O registo é apagado de forma definitiva.",
            "Anular movimento", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (resposta != MessageBoxResult.Yes) return;

        using (var db = App.AbrirDb())
        {
            var ids = linha.Ids;
            db.Movimentos.RemoveRange(db.Movimentos.Where(m => ids.Contains(m.Id)).ToList());
            db.SaveChanges();
        }
        Carregar();
    }

    [RelayCommand]
    private async Task GerarReciboAsync(MovimentoTes? linha)
    {
        if (linha is null || !linha.PodeRecibo) return;
        var id = linha.Ids[0];

        if (linha.Tipo == "Quota")
        {
            try
            {
                using var db = App.AbrirDb();
                Recibos.Abrir(db, id);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Não foi possível gerar o recibo: " + ex.Message, "Recibo",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            return;
        }

        // Receita: pergunta primeiro quem pagou
        await Dialogos.MostrarAsync(new ReciboReceitaFormViewModel(id));
    }

    [RelayCommand]
    private Task EditarAsync(MovimentoTes? linha)
    {
        if (linha is null) return Task.CompletedTask;

        IFormularioDialogo? formulario = linha.Tipo switch
        {
            "Quota" => new QuotaFormViewModel(null, linha.Ids[0]),
            "Receita" => new ReceitaFormViewModel(linha.Ids[0]),
            "Despesa" => new DespesaFormViewModel(linha.Ids[0]),
            "Fecho de bar" => new FechoBarFormViewModel(linha.Ids),
            "Transferência" => new TransferenciaFormViewModel(linha.Ids),
            _ => null
        };

        return formulario is null ? Task.CompletedTask : MostrarEAtualizarAsync(formulario);
    }

}