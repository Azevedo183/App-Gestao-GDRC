using Gdrc.Core;
using Microsoft.EntityFrameworkCore;

namespace Gdrc.Data;

public record SocioPosicao(Socio Socio, PosicaoQuotas Posicao,
    ModalidadePagamento Modalidade = ModalidadePagamento.Anual);

public static class ConsultasSocios
{
    /// <summary>Todos os sócios com devido, pago e dívida calculados para o ano indicado.</summary>
    public static List<SocioPosicao> Posicoes(GdrcDbContext db, int ano)
    {
        var quotas = db.QuotasAnuais.AsNoTracking().ToList();
        var modalidades = db.ModalidadesSocio.AsNoTracking().ToList().ToLookup(m => m.SocioId);
        var pagamentos = db.Movimentos.AsNoTracking()
            .Where(m => m.Tipo == TipoMovimento.Quota).ToList()
            .ToLookup(m => m.SocioId);

        // No ano em curso conta-se até ao mês atual; num ano passado, até dezembro
        var hoje = ano == DateTime.Today.Year
            ? DateOnly.FromDateTime(DateTime.Today)
            : new DateOnly(ano, 12, 31);

        return db.Socios.AsNoTracking().OrderBy(s => s.Numero).ToList()
            .Select(s =>
            {
                var mods = modalidades[s.Id].ToList();
                var posicao = CalculadoraQuotas.Calcular(s, quotas, mods, pagamentos[s.Id], hoje);
                return new SocioPosicao(s, posicao, CalculadoraQuotas.ModalidadeNoAno(mods, ano));
            })
            .ToList();
    }

    /// <summary>Quota mensal em vigor num ano.</summary>
    public static decimal ValorMensal(GdrcDbContext db, int ano) =>
        CalculadoraQuotas.ValorMensalDoAno(db.QuotasAnuais.AsNoTracking().ToList(), ano);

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