using Gdrc.Core;
using Microsoft.EntityFrameworkCore;

namespace Gdrc.Data;

public record SocioPosicao(Socio Socio, PosicaoQuotas Posicao);

public static class ConsultasSocios
{
    /// <summary>Todos os sócios com devido, pago e dívida calculados para o ano indicado.</summary>
    public static List<SocioPosicao> Posicoes(GdrcDbContext db, int ano)
    {
        var quotas = db.QuotasAnuais.AsNoTracking().ToList()
            .ToDictionary(q => q.Ano, q => q.Valor);

        var pagamentos = db.Movimentos.AsNoTracking()
            .Where(m => m.Tipo == TipoMovimento.Quota).ToList()
            .ToLookup(m => m.SocioId);

        return db.Socios.AsNoTracking().OrderBy(s => s.Numero).ToList()
            .Select(s => new SocioPosicao(
                s, CalculadoraQuotas.Calcular(s, quotas, pagamentos[s.Id], ano)))
            .ToList();
    }

    /// <summary>Total do último dia com fecho de bar, ou null se nunca houve.</summary>
    public static (DateOnly Data, decimal Total)? UltimoFechoBar(GdrcDbContext db)
    {
        var bar = db.Movimentos.AsNoTracking()
            .Where(m => m.Tipo == TipoMovimento.Bar).ToList();
        if (bar.Count == 0) return null;

        var data = bar.Max(m => m.Data);
        return (data, bar.Where(m => m.Data == data).Sum(m => m.Valor));
    }
}