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
    /// <summary>Gera o recibo em duplicado (Original + Duplicado) em A4 horizontal e abre o PDF para imprimir.</summary>
    public static void Abrir(GdrcDbContext db, int movimentoId)
    {
        var ficheiro = Gerar(db, movimentoId);
        Process.Start(new ProcessStartInfo(ficheiro) { UseShellExecute = true });
    }

    public static string Gerar(GdrcDbContext db, int movimentoId)
    {
        var m = db.Movimentos
        .Include(x => x.Socio)
        .First(x => x.Id == movimentoId &&
                (x.Tipo == TipoMovimento.Quota || x.Tipo == TipoMovimento.Receita));

        var ehSocio = m.Tipo == TipoMovimento.Quota;
        var numero = NumeroDoRecibo(db, m);   // atribui o próximo número do ano na primeira emissão
        var nome = ehSocio ? (m.Socio?.Nome ?? "—") : (m.PagadorRecibo ?? "—");
        var numeroSocio = ehSocio ? (m.Socio?.Numero.ToString() ?? "—") : "—";
        var valor = m.Valor.ToString("C2", Formato.Pt);
        var referente = ehSocio
            ? (m.AnoQuota is int ano ? $"Quota do ano {ano}" : "Pagamento adiantado de quotas")
            : m.Descricao;
        var forma = m.Meio switch
        {
            MeioPagamento.Dinheiro => "Dinheiro",
            MeioPagamento.MbWay => "MB WAY",
            MeioPagamento.Transferencia => "Transferência",
            MeioPagamento.Outro => "Outro",
            _ => "—"
        };
        var emitidoEm = DateTime.Now.ToString("dd/MM/yyyy HH:mm");

        var pasta = Path.Combine(Path.GetTempPath(), "GdrCepoes-Recibos");
        Directory.CreateDirectory(pasta);
        var ficheiro = Path.Combine(pasta,
            $"Recibo {numero.Replace('/', '-')} {Formato.NomeFicheiro(nome)}.pdf");

        QuestPDF.Settings.License = LicenseType.Community;
        var logo = CarregarLogo();

        Document.Create(documento =>
        {
            documento.Page(pagina =>
            {
                // A4 em horizontal: cada metade fica exatamente com o tamanho de um A5 vertical
                pagina.Size(PageSizes.A4.Landscape());
                pagina.Margin(20);
                pagina.DefaultTextStyle(t => t.FontSize(8.5f).FontColor(Colors.Black));

                pagina.Content().Row(row =>
                {
                    // Metade esquerda: Original (para o sócio)
                    row.RelativeItem().PaddingRight(12)
                        .Element(c => ComporVia(c, "Original / Sócio", logo, numero, m.Data, nome, numeroSocio, valor, referente, forma, m.Observacoes, emitidoEm, ehSocio));

                    // Linha vertical tracejada ao centro para corte
                    row.AutoItem().LineVertical(1).LineColor(Colors.Grey.Darken1).LineDashPattern(new float[] { 4, 4 });

                    // Metade direita: Duplicado (para arquivo)
                    row.RelativeItem().PaddingLeft(12)
                        .Element(c => ComporVia(c, "Duplicado / Arquivo", logo, numero, m.Data, nome, numeroSocio, valor, referente, forma, m.Observacoes, emitidoEm, ehSocio));
                });
            });
        }).GeneratePdf(ficheiro);

        return ficheiro;
    }

    private static void ComporVia(
        IContainer container,
        string viaTitulo,
        byte[]? logo,
        string numero,
        DateOnly data,
        string nome,
        string numeroSocio,
        string valor,
        string referente,
        string forma,
        string? observacoes,
        string emitidoEm,
        bool socio)
    {
        var corCabecalhoTabela = "#E6E6F5"; // tom lilás/azulado suave idêntico ao exemplo

        container.Column(col =>
        {
            // 1. Cabeçalho: Entidade + Logo | Dados do Sócio
            col.Item().Row(header =>
            {
                header.RelativeItem().Column(c =>
                {
                    c.Item().Row(r =>
                    {
                        if (logo is not null)
                            r.ConstantItem(38).PaddingRight(8).Image(logo);

                        r.RelativeItem().Column(info =>
                        {
                            info.Item().Text("G.D.R. de Cepões").Bold().FontSize(10.5f);
                            info.Item().Text("Grupo Desportivo e Recreativo de Cepões").FontSize(7.5f);
                            info.Item().Text("Cepões — Lamego").FontSize(7.5f);
                        });
                    });
                });

                header.ConstantItem(165).PaddingTop(14).AlignRight().Column(c =>
                {
                    c.Item().Text(nome).Bold().FontSize(9.5f);
                    c.Item().PaddingTop(2).Text(socio ? $"Sócio Nº {numeroSocio}" : "Não sócio")
    .FontSize(8f).FontColor(Colors.Grey.Darken2);
                });
            });

            col.Item().PaddingTop(14);

            // 2. Linha de identificação da Via
            col.Item().Row(r =>
            {
                r.RelativeItem().Text(viaTitulo).Bold().FontSize(9.5f);
                r.RelativeItem().AlignRight().Text("Este documento serve como recibo").FontSize(7.5f).FontColor(Colors.Grey.Darken1);
            });

            col.Item().PaddingTop(6);

            // 3. Tabela de Metadados (Data, Local, Pagamento, Sócio, Recibo)
            col.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(1.2f);
                    columns.RelativeColumn(1.1f);
                    columns.RelativeColumn(1.4f);
                    columns.RelativeColumn(0.9f);
                    columns.RelativeColumn(1.2f);
                });

                static IContainer HeaderCell(IContainer c) => c.Border(0.6f).BorderColor(Colors.Black).PaddingVertical(2).PaddingHorizontal(3).AlignCenter();
                static IContainer ValueCell(IContainer c) => c.Border(0.6f).BorderColor(Colors.Black).PaddingVertical(3).PaddingHorizontal(3).AlignCenter();

                table.Header(h =>
                {
                    h.Cell().Element(HeaderCell).Text("Data Emissão").Bold().FontSize(7.5f);
                    h.Cell().Element(HeaderCell).Text("Local Emissão").Bold().FontSize(7.5f);
                    h.Cell().Element(HeaderCell).Text("Forma Pagamento").Bold().FontSize(7.5f);
                    h.Cell().Element(HeaderCell).Text(socio ? "Sócio Nº" : "Tipo").Bold().FontSize(7.5f);
                    h.Cell().Element(HeaderCell).Text("Recibo Nº").Bold().FontSize(7.5f);
                });

                table.Cell().Element(ValueCell).Text($"{data:dd/MM/yyyy}").FontSize(8);
                table.Cell().Element(ValueCell).Text("Lamego").FontSize(8);
                table.Cell().Element(ValueCell).Text(forma).FontSize(8);
                table.Cell().Element(ValueCell).Text(socio ? numeroSocio : "Receita").FontSize(8);
                table.Cell().Element(ValueCell).Text(numero).Bold().FontSize(8);
            });

            col.Item().PaddingTop(8);

            // 4. Tabela principal de Designação / Valor (com altura fixa para manter o aspeto estruturado)
            col.Item().Height(260).Border(0.6f).BorderColor(Colors.Black).Column(box =>
            {
                box.Item().BorderBottom(0.6f).BorderColor(Colors.Black).Row(r =>
                {
                    r.RelativeItem().BorderRight(0.6f).BorderColor(Colors.Black).Padding(4).Text("Designação").Bold().FontSize(8);
                    r.ConstantItem(75).Padding(4).AlignRight().Text("Valor").Bold().FontSize(8);
                });

                box.Item().ExtendVertical().Row(r =>
                {
                    r.RelativeItem().BorderRight(0.6f).BorderColor(Colors.Black).Padding(6).Column(item =>
                    {
                        item.Item().Text(referente).FontSize(8.5f);
                        item.Item().PaddingTop(2).PaddingLeft(12).Text(socio ? "Quota de sócio — Isento de IVA" : "Receita do clube").Italic().FontSize(7.5f).FontColor(Colors.Grey.Darken1);
                    });

                    r.ConstantItem(75).Padding(6).AlignRight().Text(valor).FontSize(8.5f);
                });
            });

            col.Item().PaddingTop(8);

            // 5. Caixa de Observações
            col.Item().Border(0.6f).BorderColor(Colors.Black).Row(r =>
            {
                r.ConstantItem(72).Background(corCabecalhoTabela).BorderRight(0.6f).BorderColor(Colors.Black)
                    .Padding(5).Text("Observações").Bold().FontSize(7.5f);

                r.RelativeItem().Padding(5).MinHeight(38).Column(obs =>
                {
                    if (!string.IsNullOrWhiteSpace(observacoes))
                        obs.Item().Text(observacoes).FontSize(7.5f);

                    obs.Item().Text(socio ? $"Sócio: {numeroSocio} — {nome}" : $"Recebido de: {nome}").FontSize(7f).FontColor(Colors.Grey.Darken2);
                    obs.Item().Text($"Emitido por: Sistema em {emitidoEm}").FontSize(7f).FontColor(Colors.Grey.Darken2);
                });
            });

            col.Item().PaddingTop(8);

            // 6. Tabela Resumo e Total
            col.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(1.5f);
                    columns.RelativeColumn(1f);
                    columns.RelativeColumn(1f);
                });

                table.Header(h =>
                {
                    h.Cell().Border(0.6f).BorderColor(Colors.Black).Background(corCabecalhoTabela).Padding(3).AlignCenter().Text("Forma de Pagamento").Bold().FontSize(7.5f);
                    h.Cell().Border(0.6f).BorderColor(Colors.Black).Background(corCabecalhoTabela).Padding(3).AlignCenter().Text("Moeda").Bold().FontSize(7.5f);
                    h.Cell().Border(0.6f).BorderColor(Colors.Black).Background(corCabecalhoTabela).Padding(3).AlignCenter().Text("Total Linha").Bold().FontSize(7.5f);
                });

                table.Cell().Border(0.6f).BorderColor(Colors.Black).Padding(3).AlignCenter().Text(forma).FontSize(8);
                table.Cell().Border(0.6f).BorderColor(Colors.Black).Padding(3).AlignCenter().Text("EUR").FontSize(8);
                table.Cell().Border(0.6f).BorderColor(Colors.Black).Padding(3).AlignCenter().Text(valor).FontSize(8);
            });

            col.Item().PaddingTop(4).AlignRight().Row(r =>
            {
                r.ConstantItem(65).Background(corCabecalhoTabela).PaddingVertical(3).PaddingHorizontal(6)
                    .AlignCenter().Text("Total").Bold().FontSize(8.5f);
                r.ConstantItem(75).PaddingVertical(3).PaddingHorizontal(6)
                    .AlignRight().Text(valor).Bold().FontSize(8.5f);
            });

            // 7. Assinatura (no espaço livre acima do rodapé)
            col.Item().ExtendVertical().AlignBottom().PaddingBottom(10).AlignRight().Width(150).Column(sig =>
            {
                sig.Item().LineHorizontal(0.6f).LineColor(Colors.Black);
                sig.Item().PaddingTop(2).AlignCenter().Text("A Direção / O Tesoureiro").FontSize(7f);
            });
        });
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
    private static string NumeroDoRecibo(GdrcDbContext db, Movimento m)
    {
        if (m.NumeroRecibo is null)
        {
            var ano = m.Data.Year;
            var ultimo = db.Movimentos.Where(x => x.AnoRecibo == ano).Max(x => x.NumeroRecibo) ?? 0;
            m.AnoRecibo = ano;
            m.NumeroRecibo = ultimo + 1;
            db.SaveChanges();
        }
        return $"{m.AnoRecibo}/{m.NumeroRecibo:0000}";
    }
}
