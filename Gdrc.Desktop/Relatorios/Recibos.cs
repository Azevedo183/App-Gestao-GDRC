using System.Diagnostics;
using System.IO;
using System.Windows;
using Gdrc.Core;
using Gdrc.Data;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Gdrc.Desktop.Relatorios;

public static class Recibos
{
    /// <summary>Gera o recibo de um pagamento de quota e abre o PDF para imprimir.</summary>
    public static void Abrir(GdrcDbContext db, int movimentoId)
    {
        var ficheiro = Gerar(db, movimentoId);
        Process.Start(new ProcessStartInfo(ficheiro) { UseShellExecute = true });
    }

    public static string Gerar(GdrcDbContext db, int movimentoId)
    {
        var m = db.Movimentos.AsNoTracking()
            .Include(x => x.Socio)
            .First(x => x.Id == movimentoId && x.Tipo == TipoMovimento.Quota);

        var numero = $"{m.Data.Year}/{m.Id:0000}";
        var nome = m.Socio?.Nome ?? "";
        var numeroSocio = m.Socio?.Numero.ToString() ?? "—";
        var valor = m.Valor.ToString("C2", Formato.Pt);
        var referente = m.AnoQuota is int ano ? $"quota do ano {ano}" : "pagamento adiantado de quotas";
        var forma = m.Meio switch
        {
            MeioPagamento.Dinheiro => "Dinheiro",
            MeioPagamento.MbWay => "MB WAY",
            MeioPagamento.Transferencia => "Transferência",
            MeioPagamento.Outro => "Outro",
            _ => "—"
        };

        var pasta = Path.Combine(Path.GetTempPath(), "GdrCepoes-Recibos");
        Directory.CreateDirectory(pasta);
        var ficheiro = Path.Combine(pasta,
            $"Recibo {m.Data.Year}-{m.Id:0000} {Formato.NomeFicheiro(nome)}.pdf");

        QuestPDF.Settings.License = LicenseType.Community;
        var logo = CarregarLogo();

        Document.Create(documento =>
        {
            documento.Page(pagina =>
            {
                pagina.Size(PageSizes.A5.Landscape());
                pagina.Margin(30);
                pagina.DefaultTextStyle(t => t.FontSize(11));

                pagina.Header().Row(linha =>
                {
                    if (logo is not null) linha.ConstantItem(54).Image(logo);

                    linha.RelativeItem().PaddingLeft(logo is null ? 0 : 12).Column(c =>
                    {
                        c.Item().Text("G.D.R. de Cepões").Bold().FontSize(16).FontColor(Colors.Blue.Darken3);
                        c.Item().Text("Grupo Desportivo e Recreativo de Cepões — Lamego")
                            .FontSize(9.5f).FontColor(Colors.Grey.Darken1);
                    });

                    linha.ConstantItem(170).AlignRight().Column(c =>
                    {
                        c.Item().Text("RECIBO").Bold().FontSize(18);
                        c.Item().Text($"Nº {numero}").SemiBold();
                        c.Item().Text($"Data: {m.Data:dd/MM/yyyy}").FontColor(Colors.Grey.Darken1);
                    });
                });

                pagina.Content().PaddingVertical(20).Column(col =>
                {
                    col.Spacing(16);

                    col.Item().Text(t =>
                    {
                        t.DefaultTextStyle(s => s.FontSize(13).LineHeight(1.5f));
                        t.Span("Recebemos de ");
                        t.Span(nome).Bold();
                        t.Span($", sócio nº {numeroSocio}, a quantia de ");
                        t.Span(valor).Bold();
                        t.Span($", referente a {referente}.");
                    });

                    col.Item().Background(Colors.Grey.Lighten4).Padding(10)
                        .Text($"Forma de pagamento: {forma}");

                    if (!string.IsNullOrWhiteSpace(m.Observacoes))
                        col.Item().Text($"Observações: {m.Observacoes}").FontColor(Colors.Grey.Darken1);

                    col.Item().PaddingTop(26).AlignRight().Width(210).Column(c =>
                    {
                        c.Item().LineHorizontal(0.7f);
                        c.Item().PaddingTop(3).AlignCenter().Text("A Direção / O Tesoureiro").FontSize(9.5f);
                    });
                });

                pagina.Footer().AlignCenter()
                    .Text($"Emitido em {DateTime.Now:dd/MM/yyyy HH:mm}")
                    .FontSize(8).FontColor(Colors.Grey.Medium);
            });
        }).GeneratePdf(ficheiro);

        return ficheiro;
    }

    private static byte[]? CarregarLogo()
    {
        try
        {
            var recurso = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/logo.png"));
            if (recurso is null) return null;
            using var memoria = new MemoryStream();
            recurso.Stream.CopyTo(memoria);
            return memoria.ToArray();
        }
        catch
        {
            return null;   // sem logótipo, o recibo sai na mesma
        }
    }
}