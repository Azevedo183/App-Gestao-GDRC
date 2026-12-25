using Gdrc.Core;
using Gdrc.Data;
using Microsoft.EntityFrameworkCore;

namespace Gdrc.Desktop.Relatorios;

public static class Construtores
{
    // ---------- peças reutilizáveis: as mesmas cores das tabelas da aplicação ----------

    private static Balao BalaoEstado(Socio s) =>
        s.Estado == EstadoSocio.Ativo ? new("Ativo", "active") : new("Inativo", "neutral");

    private static Balao BalaoCartao(Socio s) =>
        s.Estado != EstadoSocio.Ativo ? new("—", "neutral")
        : s.Cartao == EstadoCartao.Entregue ? new("Entregue", "ok")
        : new("Pendente", "pending");

    private static Balao BalaoSituacao(PosicaoQuotas p) => p.Situacao switch
    {
        SituacaoQuotas.EmDivida => new("Em dívida", "debt"),
        SituacaoQuotas.Credito => new("Adiantado", "active"),
        SituacaoQuotas.EmDia => new("Em dia", "ok"),
        _ => new("—", "neutral")
    };

    /// <summary>Dívida a vermelho quando o sócio está em dívida.</summary>
    private static object CelulaDivida(PosicaoQuotas p) =>
        p.Situacao == SituacaoQuotas.EmDivida ? new Colorido(p.Divida, Paleta.Vermelho) : p.Divida;

    private static Balao BalaoTipo(TipoMovimento t) => t switch
    {
        TipoMovimento.Quota => new("Quota", "active"),
        TipoMovimento.Bar => new("Bar", "pending"),
        TipoMovimento.Receita => new("Receita", "ok"),
        TipoMovimento.Despesa => new("Despesa", "debt"),
        _ => new("Transferência", "neutral")
    };

    private static string NomeMeio(MeioPagamento? meio) => meio switch
    {
        MeioPagamento.Dinheiro => "Dinheiro",
        MeioPagamento.MbWay => "MB WAY",
        MeioPagamento.Transferencia => "Transferência",
        MeioPagamento.Outro => "Outro",
        _ => "—"
    };

    // ---------- relatórios ----------

    public static RelatorioTabela ListaSocios(GdrcDbContext db, bool apenasAtivos)
    {
        var posicoes = ConsultasSocios.Posicoes(db, DateTime.Today.Year)
            .Where(p => !apenasAtivos || p.Socio.Estado == EstadoSocio.Ativo)
            .ToList();

        var r = new RelatorioTabela
        {
            Titulo = apenasAtivos ? "Lista de sócios ativos" : "Lista de sócios",
            Subtitulo = $"{posicoes.Count} sócios · situação a {DateTime.Today:dd/MM/yyyy}",
            Colunas =
            {
                new("Nº", 0.6f), new("Nome", 3f), new("Estado", 1f), new("Cartão", 1f), new("Telemóvel", 1.4f),
                new("Devido", 1f, true), new("Pago", 1f, true), new("Dívida", 1f, true), new("Situação", 1.2f)
            }
        };

        foreach (var p in posicoes)
            r.Linhas.Add(new object?[]
            {
                p.Socio.Numero, p.Socio.Nome, BalaoEstado(p.Socio), BalaoCartao(p.Socio), p.Socio.Telemovel ?? "",
                p.Posicao.Devido, p.Posicao.Pago, CelulaDivida(p.Posicao), BalaoSituacao(p.Posicao)
            });

        r.Totais = new object?[]
        {
            "", "Total", "", "", "",
            posicoes.Sum(p => p.Posicao.Devido),
            posicoes.Sum(p => p.Posicao.Pago),
            posicoes.Sum(p => p.Posicao.Divida),
            ""
        };
        return r;
    }

    public static RelatorioTabela ListaSimplesSocios(GdrcDbContext db)
    {
        var posicoes = ConsultasSocios.Posicoes(db, DateTime.Today.Year);

        var r = new RelatorioTabela
        {
            Titulo = "Lista de sócios (resumo)",
            Subtitulo = $"{posicoes.Count} sócios · situação a {DateTime.Today:dd/MM/yyyy}",
            Colunas = { new("Nº", 0.6f), new("Nome", 4f), new("Estado", 1f), new("Cartão", 1f), new("Situação", 1.2f) }
        };

        foreach (var p in posicoes)
            r.Linhas.Add(new object?[]
            {
                p.Socio.Numero, p.Socio.Nome, BalaoEstado(p.Socio), BalaoCartao(p.Socio), BalaoSituacao(p.Posicao)
            });
        return r;
    }

    public static RelatorioTabela SociosEmDivida(GdrcDbContext db)
    {
        var devedores = ConsultasSocios.Posicoes(db, DateTime.Today.Year)
            .Where(p => p.Posicao.Situacao == SituacaoQuotas.EmDivida)
            .OrderBy(p => p.Socio.Numero)
            .ToList();

        var r = new RelatorioTabela
        {
            Titulo = "Sócios em dívida",
            Subtitulo = $"{devedores.Count} sócios · situação a {DateTime.Today:dd/MM/yyyy}",
            Colunas =
            {
                new("Nº", 0.6f), new("Nome", 3f), new("Cartão", 1f),
                new("Telemóvel", 1.4f), new("Email", 2.4f), new("Dívida", 1f, true)
            }
        };

        foreach (var p in devedores)
            r.Linhas.Add(new object?[]
            {
                p.Socio.Numero, p.Socio.Nome, BalaoCartao(p.Socio),
                p.Socio.Telemovel ?? "", p.Socio.Email ?? "", new Colorido(p.Posicao.Divida, Paleta.Vermelho)
            });

        r.Totais = new object?[]
        {
            "", "Total em dívida", "", "", "",
            new Colorido(devedores.Sum(p => p.Posicao.Divida), Paleta.Vermelho)
        };
        return r;
    }

    public static RelatorioTabela LivroQuotas(GdrcDbContext db, DateOnly de, DateOnly ate)
    {
        var pagamentos = db.Movimentos.AsNoTracking()
            .Include(m => m.Socio).Include(m => m.Conta)
            .Where(m => m.Tipo == TipoMovimento.Quota)
            .ToList()
            .Where(m => m.Data >= de && m.Data <= ate)
            .OrderBy(m => m.Data).ThenBy(m => m.Id)
            .ToList();

        var r = new RelatorioTabela
        {
            Titulo = "Livro de quotas",
            Subtitulo = $"{de:dd/MM/yyyy} a {ate:dd/MM/yyyy} · {pagamentos.Count} pagamentos",
            Colunas =
            {
                new("Data", 1f), new("Nº", 0.6f), new("Nome do sócio", 3.5f), new("Ano", 1.1f),
                new("Forma", 1.1f), new("Conta", 1.4f), new("Valor", 1f, true)
            }
        };

        foreach (var m in pagamentos)
            r.Linhas.Add(new object?[]
            {
                m.Data, m.Socio?.Numero, m.Socio?.Nome ?? "",
                m.AnoQuota?.ToString() ?? "Adiantamento",
                new Balao(NomeMeio(m.Meio), "neutral"), m.Conta.Nome,
                new Colorido(m.Valor, Paleta.Verde)
            });

        r.Totais = new object?[] { "", "", "Total", "", "", "", new Colorido(pagamentos.Sum(m => m.Valor), Paleta.Verde) };
        return r;
    }

    public static RelatorioTabela MapaCaixa(GdrcDbContext db, int contaId, DateOnly de, DateOnly ate,
        bool incluirQuotas = true)
    {
        var conta = db.Contas.AsNoTracking().First(c => c.Id == contaId);
        var todos = db.Movimentos.AsNoTracking()
            .Where(m => m.ContaId == contaId)
            .ToList()
            .Where(m => incluirQuotas || m.Tipo != TipoMovimento.Quota)
            .ToList();

        var saldoAnterior = conta.SaldoInicial + todos.Where(m => m.Data < de).Sum(m => m.Valor);
        var periodo = todos
            .Where(m => m.Data >= de && m.Data <= ate)
            .OrderBy(m => m.Data).ThenBy(m => m.Id)
            .ToList();

        var r = new RelatorioTabela
        {
            Titulo = incluirQuotas ? $"Mapa de caixa — {conta.Nome}" : $"Livro de caixa (sem quotas) — {conta.Nome}",
            Subtitulo = $"{de:dd/MM/yyyy} a {ate:dd/MM/yyyy} · {periodo.Count} movimentos" +
                        (incluirQuotas ? "" : " · as quotas têm livro próprio e não estão incluídas"),
            Colunas =
            {
                new("Data", 1f), new("Tipo", 1.3f), new("Descrição", 4f),
                new("Entrada", 1.1f, true), new("Saída", 1.1f, true),
                new(incluirQuotas ? "Saldo" : "Saldo s/ quotas", 1.2f, true)
            }
        };

        object Saldo(decimal s) => s < 0 ? new Colorido(s, Paleta.Vermelho) : s;

        r.Linhas.Add(new object?[] { null, "", "Saldo anterior", null, null, Saldo(saldoAnterior) });

        var saldo = saldoAnterior;
        foreach (var m in periodo)
        {
            saldo += m.Valor;

            // Receitas a verde e despesas a vermelho; as transferências só movem dinheiro entre contas
            var entrada = m.Valor > 0 ? (object)(m.Tipo == TipoMovimento.Transferencia ? m.Valor : new Colorido(m.Valor, Paleta.Verde)) : null;
            var saida = m.Valor < 0 ? (object)(m.Tipo == TipoMovimento.Transferencia ? -m.Valor : new Colorido(-m.Valor, Paleta.Vermelho)) : null;

            r.Linhas.Add(new object?[] { m.Data, BalaoTipo(m.Tipo), m.Descricao, entrada, saida, Saldo(saldo) });
        }

        r.Totais = new object?[]
        {
            "", "", "Total do período",
            new Colorido(periodo.Where(m => m.Valor > 0 && m.Tipo != TipoMovimento.Transferencia).Sum(m => m.Valor), Paleta.Verde),
            new Colorido(periodo.Where(m => m.Valor < 0 && m.Tipo != TipoMovimento.Transferencia).Sum(m => -m.Valor), Paleta.Vermelho),
            Saldo(saldo)
        };
        return r;
    }

    public static RelatorioTabela DespesasPorCapa(GdrcDbContext db, CapaArquivo? capa, DateOnly de, DateOnly ate)
    {
        var despesas = db.Movimentos.AsNoTracking()
            .Include(m => m.Conta).Include(m => m.Fornecedor)
            .Where(m => m.Tipo == TipoMovimento.Despesa)
            .ToList()
            .Where(m => m.Data >= de && m.Data <= ate)
            .Where(m => capa == null || m.Capa == capa)
            .OrderBy(m => m.Capa).ThenBy(m => m.AnoArquivo).ThenBy(m => m.NumeroArquivo).ThenBy(m => m.Data)
            .ToList();

        var r = new RelatorioTabela
        {
            Titulo = capa is null ? "Despesas por capa de arquivo" : $"Despesas — capa {capa}",
            Subtitulo = $"{de:dd/MM/yyyy} a {ate:dd/MM/yyyy} · {despesas.Count} despesas",
            Colunas =
            {
                new("Capa", 0.9f), new("Ano", 0.7f), new("Nº", 0.6f), new("Data", 1f), new("Descrição", 3.5f),
                new("Fornecedor", 2f), new("Pago por", 1.4f), new("Valor", 1.1f, true)
            }
        };

        foreach (var m in despesas)
            r.Linhas.Add(new object?[]
            {
                m.Capa is null ? "" : new Balao(m.Capa.ToString()!, m.Capa == CapaArquivo.Grupo ? "active" : "pending"),
                m.AnoArquivo, m.NumeroArquivo, m.Data, m.Descricao,
                m.Fornecedor?.Nome ?? "", m.Conta.Nome, new Colorido(-m.Valor, Paleta.Vermelho)
            });

        r.Totais = new object?[]
        {
            "", "", "", "", "Total", "", "", new Colorido(despesas.Sum(m => -m.Valor), Paleta.Vermelho)
        };
        return r;
    }
}