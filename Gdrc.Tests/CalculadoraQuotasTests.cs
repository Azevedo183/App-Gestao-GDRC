using System;
using System.Collections.Generic;
using System.Text;
using Gdrc.Core;
using Xunit;

namespace Gdrc.Tests;

public class CalculadoraQuotasTests
{
    // 2026 = 10 €, 2027 = 20 €
    static readonly Dictionary<int, decimal> Quotas = new() { [2026] = 10m, [2027] = 20m };

    static Socio Ativo(int anoEntrada = 2026) =>
        new() { Nome = "Teste", Estado = EstadoSocio.Ativo, AnoEntrada = anoEntrada };

    static Movimento Pagamento(decimal valor) =>
        new() { Tipo = TipoMovimento.Quota, Valor = valor };

    [Fact]
    public void Socio_que_pagou_a_quota_do_ano_esta_em_dia()
    {
        var p = CalculadoraQuotas.Calcular(Ativo(), Quotas, new[] { Pagamento(10m) }, 2026);

        Assert.Equal(SituacaoQuotas.EmDia, p.Situacao);
        Assert.Equal(0m, p.Divida);
    }

    [Fact]
    public void Socio_que_nao_pagou_esta_em_divida()
    {
        var p = CalculadoraQuotas.Calcular(Ativo(), Quotas, Array.Empty<Movimento>(), 2026);

        Assert.Equal(SituacaoQuotas.EmDivida, p.Situacao);
        Assert.Equal(10m, p.Divida);
    }

    [Fact]
    public void Adiantamento_fica_como_credito_e_cobre_o_ano_seguinte()
    {
        var pagos = new[] { Pagamento(10m), Pagamento(20m) };   // 2026 + adiantamento de 2027

        var em2026 = CalculadoraQuotas.Calcular(Ativo(), Quotas, pagos, 2026);
        Assert.Equal(SituacaoQuotas.Credito, em2026.Situacao);
        Assert.Equal(-20m, em2026.Divida);

        var em2027 = CalculadoraQuotas.Calcular(Ativo(), Quotas, pagos, 2027);
        Assert.Equal(SituacaoQuotas.EmDia, em2027.Situacao);
    }

    [Fact]
    public void Ano_sem_valor_definido_usa_o_ultimo_valor_conhecido()
    {
        // 2026 (10) + 2027 (20) + 2028 (sem valor definido, repete 20) = 50
        var p = CalculadoraQuotas.Calcular(Ativo(), Quotas, Array.Empty<Movimento>(), 2028);

        Assert.Equal(50m, p.Devido);
    }

    [Fact]
    public void Socio_inativo_sem_pagamentos_nao_tem_obrigacao()
    {
        var inativo = new Socio { Nome = "Teste", Estado = EstadoSocio.Inativo, AnoEntrada = 2026 };

        var p = CalculadoraQuotas.Calcular(inativo, Quotas, Array.Empty<Movimento>(), 2026);

        Assert.Equal(SituacaoQuotas.SemObrigacao, p.Situacao);
    }

    [Fact]
    public void Socio_mensal_deve_os_meses_desde_o_inicio_do_ano_de_quotas()
    {
        var quotas = new List<QuotaAnual> { new() { Ano = 2026, Valor = 10m, ValorMensal = 2m, MesInicio = 8 } };
        var mods = new List<ModalidadeSocio> { new() { AnoInicio = 2026, Modalidade = ModalidadePagamento.Mensal } };

        var p = CalculadoraQuotas.Calcular(Ativo(), quotas, mods, new[] { Pagamento(4m) }, new DateOnly(2026, 12, 15));

        Assert.Equal(10m, p.Devido);      // agosto a dezembro: 5 meses x 2 €
        Assert.Equal(6m, p.Divida);
        Assert.Equal(SituacaoQuotas.EmDivida, p.Situacao);
    }

    [Fact]
    public void Mensal_em_2026_e_anual_em_2027_mantem_cada_ano_com_a_sua_modalidade()
    {
        var quotas = new List<QuotaAnual>
        {
            new() { Ano = 2026, Valor = 10m, ValorMensal = 2m, MesInicio = 8 },
            new() { Ano = 2027, Valor = 20m, ValorMensal = 2m }
        };
        var mods = new List<ModalidadeSocio>
        {
            new() { AnoInicio = 2026, Modalidade = ModalidadePagamento.Mensal },
            new() { AnoInicio = 2027, Modalidade = ModalidadePagamento.Anual }
        };

        var p = CalculadoraQuotas.Calcular(Ativo(), quotas, mods, new[] { Pagamento(4m) }, new DateOnly(2027, 1, 10));

        Assert.Equal(30m, p.Devido);      // 2026: 10 € (mensal) + 2027: 20 € (anual)
        Assert.Equal(26m, p.Divida);
    }
    [Fact]
    public void Socio_mensal_inscrito_em_novembro_so_deve_novembro_e_dezembro()
    {
        var quotas = new List<QuotaAnual> { new() { Ano = 2026, Valor = 10m, ValorMensal = 2m, MesInicio = 8 } };
        var mods = new List<ModalidadeSocio> { new() { AnoInicio = 2026, Modalidade = ModalidadePagamento.Mensal } };
        var socio = new Socio { Nome = "Teste", Estado = EstadoSocio.Ativo, AnoEntrada = 2026, MesEntrada = 11 };

        var p = CalculadoraQuotas.Calcular(socio, quotas, mods, Array.Empty<Movimento>(), new DateOnly(2026, 12, 28));

        Assert.Equal(4m, p.Devido);      // novembro e dezembro: 2 meses x 2 €
    }
}