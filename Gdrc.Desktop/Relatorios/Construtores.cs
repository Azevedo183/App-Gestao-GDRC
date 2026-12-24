using Gdrc.Core;
using Gdrc.Data;
using Microsoft.EntityFrameworkCore;
using Gdrc.Desktop.ViewModels;
namespace Gdrc.Desktop.Relatorios;

public static class Construtores
{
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
                new("Nº", 0.6f), new("Nome", 3f), new("Estado", 1f), new("Cartão", 1f),
                new("Telemóvel", 1.4f), new("Devido", 1f, true), new("Pago", 1f, true), new("Dívida", 1f, true)
            }
        };

        foreach (var p in posicoes)
            r.Linhas.Add(new object?[]
            {
                p.Socio.Numero, p.Socio.Nome,
                p.Socio.Estado == EstadoSocio.Ativo ? "Ativo" : "Inativo",
                p.Socio.Cartao == EstadoCartao.Entregue ? "Entregue" : "Pendente",
                p.Socio.Telemovel ?? "",
                p.Posicao.Devido, p.Posicao.Pago, p.Posicao.Divida
            });

        r.Totais = new object?[]
        {
            "", "Total", "", "", "",
            posicoes.Sum(p => p.Posicao.Devido),
            posicoes.Sum(p => p.Posicao.Pago),
            posicoes.Sum(p => p.Posicao.Divida)
        };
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
                p.Socio.Numero, p.Socio.Nome,
                p.Socio.Cartao == EstadoCartao.Entregue ? "Entregue" : "Pendente",
                p.Socio.Telemovel ?? "", p.Socio.Email ?? "", p.Posicao.Divida
            });

        r.Totais = new object?[] { "", "Total em dívida", "", "", "", devedores.Sum(p => p.Posicao.Divida) };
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
                new("Data", 1f), new("Tipo", 1.2f), new("Descrição", 4f),
                new("Entrada", 1.1f, true), new("Saída", 1.1f, true),
                new(incluirQuotas ? "Saldo" : "Saldo s/ quotas", 1.2f, true)
            }
        };

        r.Linhas.Add(new object?[] { null, "", "Saldo anterior", null, null, saldoAnterior });

        var saldo = saldoAnterior;
        foreach (var m in periodo)
        {
            saldo += m.Valor;
            r.Linhas.Add(new object?[]
            {
                m.Data, NomeTipo(m.Tipo), m.Descricao,
                m.Valor > 0 ? m.Valor : null,
                m.Valor < 0 ? -m.Valor : null,
                saldo
            });
        }

        r.Totais = new object?[]
        {
            "", "", "Total do período",
            periodo.Where(m => m.Valor > 0).Sum(m => m.Valor),
            periodo.Where(m => m.Valor < 0).Sum(m => -m.Valor),
            saldo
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
                p.Socio.Numero, p.Socio.Nome,
                p.Socio.Estado == EstadoSocio.Ativo ? "Ativo" : "Inativo",
                p.Socio.Cartao == EstadoCartao.Entregue ? "Entregue" : "Pendente",
                Textos.Situacao(p.Posicao.Situacao)   // Em dia, Adiantado, Em dívida ou —
            });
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
                m.AnoQuota?.ToString() ?? "Adiantamento", NomeMeio(m.Meio), m.Conta.Nome, m.Valor
            });

        r.Totais = new object?[] { "", "", "Total", "", "", "", pagamentos.Sum(m => m.Valor) };
        return r;
    }

    private static string NomeMeio(MeioPagamento? meio) => meio switch
    {
        MeioPagamento.Dinheiro => "Dinheiro",
        MeioPagamento.MbWay => "MB WAY",
        MeioPagamento.Transferencia => "Transferência",
        MeioPagamento.Outro => "Outro",
        _ => "—"
    };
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
                new("Capa", 0.8f), new("Ano", 0.7f), new("Nº", 0.6f), new("Data", 1f), new("Descrição", 3.5f),
                new("Fornecedor", 2f), new("Pago por", 1.4f), new("Valor", 1.1f, true)
            }
        };

        foreach (var m in despesas)
            r.Linhas.Add(new object?[]
            {
                m.Capa?.ToString() ?? "", m.AnoArquivo, m.NumeroArquivo, m.Data, m.Descricao,
                m.Fornecedor?.Nome ?? "", m.Conta.Nome, -m.Valor
            });

        r.Totais = new object?[] { "", "", "", "", "Total", "", "", despesas.Sum(m => -m.Valor) };
        return r;
    }

    private static string NomeTipo(TipoMovimento t) => t switch
    {
        TipoMovimento.Quota => "Quota",
        TipoMovimento.Bar => "Bar",
        TipoMovimento.Receita => "Receita",
        TipoMovimento.Despesa => "Despesa",
        TipoMovimento.Transferencia => "Transferência",
        _ => t.ToString()
    };
}