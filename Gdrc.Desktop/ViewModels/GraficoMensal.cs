using System.Globalization;
using Gdrc.Core;

namespace Gdrc.Desktop.ViewModels;

public record BarraMes(string Mes, double AlturaReceitas, double AlturaDespesas,
    string Titulo, string TextoReceitas, string TextoDespesas, string TextoSaldo, bool SaldoPositivo);

public static class GraficoMensal
{
    /// <summary>
    /// Receitas (quotas, bar e outras receitas) contra despesas nos últimos meses.
    /// As transferências ficam de fora: movem dinheiro entre contas, não entra nem sai do clube.
    /// </summary>
    public static List<BarraMes> Construir(IEnumerable<Movimento> movimentos, DateTime hoje, int meses = 6)
    {
        var lista = movimentos.ToList();
        var pt = CultureInfo.GetCultureInfo("pt-PT");
        var inicio = new DateTime(hoje.Year, hoje.Month, 1);

        var dados = Enumerable.Range(0, meses)
            .Select(i => inicio.AddMonths(i - (meses - 1)))
            .Select(mes => (
                Mes: mes,
                Receitas: lista
                    .Where(m => m.Data.Year == mes.Year && m.Data.Month == mes.Month &&
                                (m.Tipo == TipoMovimento.Quota || m.Tipo == TipoMovimento.Bar ||
                                 m.Tipo == TipoMovimento.Receita))
                    .Sum(m => m.Valor),
                Despesas: lista
                    .Where(m => m.Data.Year == mes.Year && m.Data.Month == mes.Month &&
                                m.Tipo == TipoMovimento.Despesa)
                    .Sum(m => -m.Valor)))
            .ToList();

        var maximo = Math.Max(1m, dados.Max(d => Math.Max(d.Receitas, d.Despesas)));
        const double alturaMaxima = 150;

        return dados.Select(d =>
        {
            var saldo = d.Receitas - d.Despesas;
            return new BarraMes(
                d.Mes.ToString("MMM", pt),
                d.Receitas > 0 ? Math.Max(4, (double)(d.Receitas / maximo) * alturaMaxima) : 0,
                d.Despesas > 0 ? Math.Max(4, (double)(d.Despesas / maximo) * alturaMaxima) : 0,
                d.Mes.ToString("MMMM yyyy", pt),
                $"Receitas: +{d.Receitas.ToString("C2", pt)}",
                $"Despesas: −{d.Despesas.ToString("C2", pt)}",
                $"Saldo: {(saldo >= 0 ? "+" : "−")}{Math.Abs(saldo).ToString("C2", pt)}",
                saldo >= 0);
        }).ToList();
    }
}