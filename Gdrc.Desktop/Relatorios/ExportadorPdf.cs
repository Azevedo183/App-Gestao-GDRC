using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Gdrc.Desktop.Relatorios;

public static class ExportadorPdf
{
    public static void Gerar(RelatorioTabela r, string caminho)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        Document.Create(documento =>
        {
            documento.Page(pagina =>
            {
                pagina.Size(r.Horizontal ? PageSizes.A4.Landscape() : PageSizes.A4);
                pagina.Margin(28);
                pagina.DefaultTextStyle(t => t.FontSize(9));

                pagina.Header().PaddingBottom(10).Column(coluna =>
                {
                    coluna.Item().Text("G.D.R. de Cepões").FontSize(9).FontColor(Colors.Grey.Darken1);
                    coluna.Item().Text(r.Titulo).FontSize(18).Bold().FontColor(Colors.Blue.Darken3);
                    if (r.Subtitulo != "")
                        coluna.Item().Text(r.Subtitulo).FontColor(Colors.Grey.Darken1);
                });

                pagina.Content().Table(tabela =>
                {
                    tabela.ColumnsDefinition(colunas =>
                    {
                        foreach (var c in r.Colunas) colunas.RelativeColumn(c.Peso);
                    });

                    tabela.Header(cabecalho =>
                    {
                        foreach (var c in r.Colunas)
                            Celula(cabecalho.Cell().Background(Colors.Blue.Darken3), c.Direita)
                                .Text(c.Titulo).Bold().FontColor(Colors.White);
                    });

                    for (var i = 0; i < r.Linhas.Count; i++)
                    {
                        var fundo = i % 2 == 0 ? Colors.White : Colors.Grey.Lighten4;
                        for (var j = 0; j < r.Colunas.Count; j++)
                            Celula(tabela.Cell().Background(fundo), r.Colunas[j].Direita)
                                .Text(Formato.Texto(r.Linhas[i][j]));
                    }

                    if (r.Totais is not null)
                        for (var j = 0; j < r.Colunas.Count; j++)
                            Celula(tabela.Cell().Background(Colors.Grey.Lighten3), r.Colunas[j].Direita)
                                .Text(Formato.Texto(r.Totais[j])).Bold();
                });

                pagina.Footer().Row(linha =>
                {
                    linha.RelativeItem()
                        .Text($"Gerado em {DateTime.Now:dd/MM/yyyy HH:mm}")
                        .FontSize(8).FontColor(Colors.Grey.Darken1);

                    linha.RelativeItem().AlignRight().Text(texto =>
                    {
                        texto.DefaultTextStyle(t => t.FontSize(8).FontColor(Colors.Grey.Darken1));
                        texto.Span("Página ");
                        texto.CurrentPageNumber();
                        texto.Span(" de ");
                        texto.TotalPages();
                    });
                });
            });
        }).GeneratePdf(caminho);
    }

    private static IContainer Celula(IContainer container, bool alinharDireita)
    {
        var c = container
            .BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2)
            .PaddingVertical(4).PaddingHorizontal(5);
        return alinharDireita ? c.AlignRight() : c;
    }
}