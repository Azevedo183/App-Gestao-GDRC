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
}