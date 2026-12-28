namespace Gdrc.Core;

public enum SituacaoQuotas { SemObrigacao, EmDia, EmDivida, Credito }

public record PosicaoQuotas(decimal Devido, decimal Pago, decimal Divida, SituacaoQuotas Situacao);

/// <summary>Regra pura: sem base de dados, fácil de testar.</summary>
public static class CalculadoraQuotas
{
    /// <summary>Versão simples (só quota anual), mantida para os testes antigos.</summary>
    public static PosicaoQuotas Calcular(
        Socio socio,
        IReadOnlyDictionary<int, decimal> quotaPorAno,
        IEnumerable<Movimento> movimentosDoSocio,
        int anoAtual) =>
        Calcular(socio,
            quotaPorAno.Select(kv => new QuotaAnual { Ano = kv.Key, Valor = kv.Value }).ToList(),
            Array.Empty<ModalidadeSocio>(),
            movimentosDoSocio,
            new DateOnly(anoAtual, 12, 31));

    /// <summary>Versão completa: modalidade (anual ou mensal) por ano e meses decorridos até "hoje".</summary>
    public static PosicaoQuotas Calcular(
        Socio socio,
        IReadOnlyCollection<QuotaAnual> quotas,
        IReadOnlyCollection<ModalidadeSocio> modalidades,
        IEnumerable<Movimento> movimentosDoSocio,
        DateOnly hoje)
    {
        var pago = movimentosDoSocio
            .Where(m => m.Tipo == TipoMovimento.Quota)
            .Sum(m => m.Valor);

        decimal devido = 0;
        if (socio.Estado == EstadoSocio.Ativo)
        {
            for (var ano = socio.AnoEntrada; ano <= hoje.Year; ano++)
                devido += DevidoNoAno(ano, socio, quotas, ModalidadeNoAno(modalidades, ano), hoje);
        }

        var divida = devido - pago;
        var situacao =
            devido == 0 && pago == 0 ? SituacaoQuotas.SemObrigacao :
            divida > 0 ? SituacaoQuotas.EmDivida :
            divida < 0 ? SituacaoQuotas.Credito :
            SituacaoQuotas.EmDia;

        return new PosicaoQuotas(devido, pago, divida, situacao);
    }

    /// <summary>Modalidade que vale num ano: o último registo com início até esse ano (sem registos, é anual).</summary>
    public static ModalidadePagamento ModalidadeNoAno(IEnumerable<ModalidadeSocio> modalidades, int ano) =>
        modalidades
            .Where(m => m.AnoInicio <= ano)
            .OrderByDescending(m => m.AnoInicio)
            .Select(m => m.Modalidade)
            .DefaultIfEmpty(ModalidadePagamento.Anual)
            .First();

    /// <summary>Quota mensal num ano (a do próprio ano ou a do último ano definido).</summary>
    public static decimal ValorMensalDoAno(IReadOnlyCollection<QuotaAnual> quotas, int ano)
    {
        var c = ConfigDoAno(quotas, ano);
        return c.ValorMensal > 0 ? c.ValorMensal : Math.Round(c.Valor / 12m, 2);
    }

    /// <summary>Quota anual num ano (versão com dicionário, usada no ecrã inicial).</summary>
    public static decimal ValorDaQuota(IReadOnlyDictionary<int, decimal> quotaPorAno, int ano)
    {
        var referencia = quotaPorAno.Keys.Where(k => k <= ano).DefaultIfEmpty(-1).Max();
        if (referencia < 0)
            throw new InvalidOperationException(
                $"Não há valor de quota definido para {ano} nem para anos anteriores.");
        return quotaPorAno[referencia];
    }

    private static QuotaAnual ConfigDoAno(IReadOnlyCollection<QuotaAnual> quotas, int ano) =>
        quotas.Where(q => q.Ano <= ano).OrderByDescending(q => q.Ano).FirstOrDefault()
        ?? throw new InvalidOperationException(
            $"Não há valor de quota definido para {ano} nem para anos anteriores.");

    private static decimal DevidoNoAno(int ano, Socio socio, IReadOnlyCollection<QuotaAnual> quotas,
        ModalidadePagamento modalidade, DateOnly hoje)
    {
        var config = ConfigDoAno(quotas, ano);
        if (modalidade == ModalidadePagamento.Anual) return config.Valor;

        // Mensal: meses decorridos desde o início desse ano (o mês de início só vale no próprio ano)...
        var mesInicio = Math.Clamp(quotas.FirstOrDefault(q => q.Ano == ano)?.MesInicio ?? 1, 1, 12);

        // ...e, no ano em que o sócio entrou, só a partir do mês em que se inscreveu
        if (ano == socio.AnoEntrada)
            mesInicio = Math.Max(mesInicio, Math.Clamp(socio.MesEntrada, 1, 12));

        var ultimoMes = ano < hoje.Year ? 12 : hoje.Month;
        var meses = Math.Max(0, ultimoMes - mesInicio + 1);
        return meses * ValorMensalDoAno(quotas, ano);
    }
}