using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gdrc.Core;
using Gdrc.Data;
using Microsoft.EntityFrameworkCore;
using MaterialDesignThemes.Wpf;

namespace Gdrc.Desktop.ViewModels;

public record MovimentoRecente(string Tipo, string Descricao, DateOnly Data, string Etiqueta,
    bool EtiquetaVerde, decimal Valor, bool Negativo);

public record BarraMes(string Mes, double AlturaEntradas, double AlturaSaidas,
    string TextoEntradas, string TextoSaidas);

public record AlertaLinha(string Destaque, string Resto, string Destino,
    PackIconKind Icone = PackIconKind.AlertCircleOutline, string Cor = "#C62828");

public partial class InicioViewModel : ObservableObject
{
    private readonly Action<string> _navegar;

    [ObservableProperty] private string _chipAno = "";

    [ObservableProperty] private int _sociosAtivos;
    [ObservableProperty] private double _percentagemAtivos;
    [ObservableProperty] private string _textoAtivos = "";

    [ObservableProperty] private string _quotasEmAtraso = "—";
    [ObservableProperty] private string _textoAtraso = "";

    [ObservableProperty] private string _ultimoFecho = "—";
    [ObservableProperty] private string _textoFecho = "Sem fechos registados";

    [ObservableProperty] private string _saldoDisponivel = "—";
    [ObservableProperty] private bool _saldoNegativo;

    [ObservableProperty] private bool _semMovimentos;

    public ObservableCollection<MovimentoRecente> Recentes { get; } = new();
    public ObservableCollection<BarraMes> Meses { get; } = new();
    public ObservableCollection<AlertaLinha> Alertas { get; } = new();

    public InicioViewModel(Action<string> navegar)
    {
        _navegar = navegar;
        Atualizar();
    }

    [RelayCommand]
    private void IrPara(string destino)
    {
        if (destino != "") _navegar(destino);
    }

    private static string Plural(int n, string um, string varios) => n == 1 ? $"1 {um}" : $"{n} {varios}";

    private void Atualizar()
    {
        var hoje = DateTime.Today;
        using var db = App.AbrirDb();

        var contas = db.Contas.AsNoTracking().ToList();
        var movimentos = db.Movimentos.AsNoTracking().Include(m => m.Conta).Include(m => m.Socio).ToList();
        var quotas = db.QuotasAnuais.AsNoTracking().ToList().ToDictionary(q => q.Ano, q => q.Valor);
        var alertas = new List<AlertaLinha>();

        // ----- Etiqueta do ano -----
        var temQuota = quotas.Keys.Any(k => k <= hoje.Year);
        ChipAno = temQuota
            ? $"Ano de {hoje.Year} · Quota {CalculadoraQuotas.ValorDaQuota(quotas, hoje.Year):C2}"
            : $"Ano de {hoje.Year} · Quota por definir";

        // ----- Sócios e quotas -----
        try
        {
            var posicoes = ConsultasSocios.Posicoes(db, hoje.Year);
            var ativos = posicoes.Where(p => p.Socio.Estado == EstadoSocio.Ativo).ToList();

            SociosAtivos = ativos.Count;
            PercentagemAtivos = posicoes.Count == 0 ? 0 : ativos.Count * 100.0 / posicoes.Count;
            TextoAtivos = $"de {posicoes.Count} registados ({PercentagemAtivos:0}%)";

            var devedores = posicoes.Where(p => p.Posicao.Situacao == SituacaoQuotas.EmDivida).ToList();
            QuotasEmAtraso = devedores.Count.ToString();
            TextoAtraso = $"Sócios em dívida · Total: {devedores.Sum(p => p.Posicao.Divida):C2}";

            if (devedores.Count > 0)
                alertas.Add(new AlertaLinha(Plural(devedores.Count, "sócio", "sócios"), "com quota em atraso", "Socios",
                    PackIconKind.ClockAlertOutline, "#C62828"));

            var semCartao = ativos.Count(p => p.Socio.Cartao == EstadoCartao.Pendente);
            if (semCartao > 0)
                alertas.Add(new AlertaLinha(Plural(semCartao, "cartão", "cartões"), "por entregar", "Socios",
                    PackIconKind.CardAccountDetailsOutline, "#F59E0B"));

        }
        catch (InvalidOperationException)   // quotas ainda não definidas
        {
            QuotasEmAtraso = "—";
            TextoAtraso = "Define o valor da quota";
            alertas.Add(new AlertaLinha("Quota por definir", "— configura o valor em Configurações", "Configuracoes",
                PackIconKind.CogOutline, "#F59E0B"));
        }

        if (temQuota && !quotas.ContainsKey(hoje.Year))
        {
            var anoRef = quotas.Keys.Where(k => k <= hoje.Year).Max();
            alertas.Add(new AlertaLinha($"Quota de {hoje.Year}", $"ainda não definida (a usar a de {anoRef})", "Configuracoes",
                PackIconKind.CogOutline, "#F59E0B"));
        }

        // ----- Saldo das contas -----
        var saldos = contas
            .Select(c => (Conta: c, Saldo: c.SaldoInicial + movimentos.Where(m => m.ContaId == c.Id).Sum(m => m.Valor)))
            .ToList();
        var total = saldos.Sum(s => s.Saldo);
        SaldoDisponivel = total.ToString("C2");
        SaldoNegativo = total < 0;

        var negativas = saldos.Where(s => s.Saldo < 0).ToList();
        if (negativas.Count > 0)
            alertas.Add(new AlertaLinha(Plural(negativas.Count, "conta", "contas"),
                "com saldo negativo: " + string.Join(", ", negativas.Select(s => s.Conta.Nome)), "Tesouraria",
                PackIconKind.AlertOutline, "#C62828"));

        // ----- Último fecho de bar -----
        var bar = movimentos.Where(m => m.Tipo == TipoMovimento.Bar).ToList();
        if (bar.Count > 0)
        {
            var dia = bar.Max(m => m.Data);
            var doDia = bar.Where(m => m.Data == dia).ToList();
            UltimoFecho = doDia.Sum(m => m.Valor).ToString("C2");
            TextoFecho = $"Fecho: {dia:dd/MM/yyyy} ({string.Join(", ", doDia.Select(m => m.Conta.Nome).Distinct())})";
        }

        // ----- Atividade recente -----
        var recentes = new List<(DateOnly Data, int Id, MovimentoRecente Linha)>();

        foreach (var m in movimentos.Where(m => m.Tipo == TipoMovimento.Quota))
            recentes.Add((m.Data, m.Id,
                new MovimentoRecente("Quota", m.Socio?.Nome ?? "", m.Data, "Pago", true, m.Valor, false)));

        foreach (var g in bar.GroupBy(m => (m.Data, m.ContaId)))
            recentes.Add((g.Key.Data, g.Max(m => m.Id),
                new MovimentoRecente("Fecho", "Fecho de bar", g.Key.Data, g.First().Conta.Nome, false,
                    g.Sum(m => m.Valor), false)));

        foreach (var m in movimentos.Where(m => m.Tipo == TipoMovimento.Receita))
            recentes.Add((m.Data, m.Id,
                new MovimentoRecente("Receita", m.Descricao, m.Data, m.Conta.Nome, false, m.Valor, false)));

        foreach (var m in movimentos.Where(m => m.Tipo == TipoMovimento.Despesa))
            recentes.Add((m.Data, m.Id,
                new MovimentoRecente("Despesa", m.Descricao, m.Data, m.Conta.Nome, false, m.Valor, true)));

        foreach (var g in movimentos.Where(m => m.Tipo == TipoMovimento.Transferencia && m.TransferenciaId != null)
                                    .GroupBy(m => m.TransferenciaId))
        {
            var saida = g.FirstOrDefault(m => m.Valor < 0);
            var entrada = g.FirstOrDefault(m => m.Valor > 0);
            recentes.Add((g.First().Data, g.Max(m => m.Id),
                new MovimentoRecente("Transferência", g.First().Descricao, g.First().Data,
                    $"{saida?.Conta.Nome} → {entrada?.Conta.Nome}", false, entrada?.Valor ?? 0, false)));
        }

        Recentes.Clear();
        foreach (var r in recentes.OrderByDescending(r => r.Data).ThenByDescending(r => r.Id).Take(6))
            Recentes.Add(r.Linha);
        SemMovimentos = Recentes.Count == 0;

        // ----- Resumo financeiro: últimos 6 meses (as transferências ficam de fora) -----
        var meses = Enumerable.Range(0, 6)
            .Select(i => new DateTime(hoje.Year, hoje.Month, 1).AddMonths(i - 5))
            .ToList();

        var dados = meses.Select(mes => (
            Mes: mes,
            Entradas: movimentos
                .Where(m => m.Data.Year == mes.Year && m.Data.Month == mes.Month &&
                            (m.Tipo == TipoMovimento.Quota || m.Tipo == TipoMovimento.Bar || m.Tipo == TipoMovimento.Receita))
                .Sum(m => m.Valor),
            Saidas: movimentos
                .Where(m => m.Data.Year == mes.Year && m.Data.Month == mes.Month && m.Tipo == TipoMovimento.Despesa)
                .Sum(m => -m.Valor))).ToList();

        var maximo = Math.Max(1m, dados.Max(d => Math.Max(d.Entradas, d.Saidas)));
        const double alturaMaxima = 150;

        Meses.Clear();
        foreach (var d in dados)
            Meses.Add(new BarraMes(
                d.Mes.ToString("MMM"),
                d.Entradas > 0 ? Math.Max(3, (double)(d.Entradas / maximo) * alturaMaxima) : 0,
                d.Saidas > 0 ? Math.Max(3, (double)(d.Saidas / maximo) * alturaMaxima) : 0,
                $"{d.Mes:MMMM yyyy}: entradas {d.Entradas:C2}",
                $"{d.Mes:MMMM yyyy}: saídas {d.Saidas:C2}"));

        // ----- Alertas -----
        Alertas.Clear();
        if (alertas.Count == 0)
            alertas.Add(new AlertaLinha("Tudo em ordem", "", "", PackIconKind.CheckCircleOutline, "#4CAF50"));
        foreach (var a in alertas) Alertas.Add(a);


    }

    [RelayCommand]
    private async Task RegistarQuotaAsync()
    {
        if (await Dialogos.MostrarAsync(new QuotaFormViewModel())) Atualizar();
    }
}