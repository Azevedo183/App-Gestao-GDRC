using System;
using System.Collections.Generic;
using System.Text;

namespace Gdrc.Core;

public enum SituacaoQuotas { SemObrigacao, EmDia, EmDivida, Credito }

public record PosicaoQuotas(decimal Devido, decimal Pago, decimal Divida, SituacaoQuotas Situacao);

/// <summary>Regra pura: sem base de dados, fácil de testar.</summary>
public static class CalculadoraQuotas
{
    public static PosicaoQuotas Calcular(
        Socio socio,
        IReadOnlyDictionary<int, decimal> quotaPorAno,
        IEnumerable<Movimento> movimentosDoSocio,
        int anoAtual)
    {
        var pago = movimentosDoSocio
            .Where(m => m.Tipo == TipoMovimento.Quota)
            .Sum(m => m.Valor);

        decimal devido = 0;
        if (socio.Estado == EstadoSocio.Ativo)
        {
            for (var ano = socio.AnoEntrada; ano <= anoAtual; ano++)
                devido += ValorDaQuota(quotaPorAno, ano);
        }

        var divida = devido - pago;

        var situacao =
            devido == 0 && pago == 0 ? SituacaoQuotas.SemObrigacao :
            divida > 0 ? SituacaoQuotas.EmDivida :
            divida < 0 ? SituacaoQuotas.Credito :
            SituacaoQuotas.EmDia;

        return new PosicaoQuotas(devido, pago, divida, situacao);
    }

    /// <summary>
    /// Valor da quota num ano: o do próprio ano ou, se não existir,
    /// o do último ano anterior que tenha valor definido.
    /// </summary>
    public static decimal ValorDaQuota(IReadOnlyDictionary<int, decimal> quotaPorAno, int ano)
    {
        var referencia = quotaPorAno.Keys.Where(k => k <= ano).DefaultIfEmpty(-1).Max();
        if (referencia < 0)
            throw new InvalidOperationException(
                $"Não há valor de quota definido para {ano} nem para anos anteriores.");
        return quotaPorAno[referencia];
    }
}
