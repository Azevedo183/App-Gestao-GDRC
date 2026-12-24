using ClosedXML.Excel;

namespace Gdrc.Desktop.Relatorios;

public static class ExportadorExcel
{
    public static void Gerar(RelatorioTabela r, string caminho)
    {
        using var livro = new XLWorkbook();
        var folha = livro.Worksheets.Add(NomeFolha(r.Titulo));

        folha.Cell(1, 1).Value = r.Titulo;
        folha.Cell(1, 1).Style.Font.Bold = true;
        folha.Cell(1, 1).Style.Font.FontSize = 14;
        folha.Cell(2, 1).Value = r.Subtitulo;

        const int linhaCabecalho = 4;
        for (var j = 0; j < r.Colunas.Count; j++)
        {
            var celula = folha.Cell(linhaCabecalho, j + 1);
            celula.Value = r.Colunas[j].Titulo;
            celula.Style.Font.Bold = true;
            celula.Style.Font.FontColor = XLColor.White;
            celula.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E3FBF");
            if (r.Colunas[j].Direita)
                celula.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        }

        var linha = linhaCabecalho;
        foreach (var valores in r.Linhas)
            Escrever(folha, ++linha, valores, negrito: false);
        var ultimaLinhaDados = linha;

        if (r.Totais is not null)
            Escrever(folha, ++linha, r.Totais, negrito: true);

        // Linhas leves à volta da tabela (ajudam na leitura em papel)
        var tabela = folha.Range(linhaCabecalho, 1, linha, r.Colunas.Count);
        tabela.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        tabela.Style.Border.InsideBorderColor = XLColor.FromHtml("#E2E8F0");
        tabela.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        tabela.Style.Border.OutsideBorderColor = XLColor.FromHtml("#CBD5E1");

        if (r.Linhas.Count > 0)
            folha.Range(linhaCabecalho, 1, ultimaLinhaDados, r.Colunas.Count).SetAutoFilter();

        folha.SheetView.FreezeRows(linhaCabecalho);
        folha.Columns().AdjustToContents(linhaCabecalho, linha);   // ignora o título, que é comprido

        // ----- Impressão -----
        var impressao = folha.PageSetup;
        impressao.PaperSize = XLPaperSize.A4Paper;
        impressao.PageOrientation = r.Horizontal ? XLPageOrientation.Landscape : XLPageOrientation.Portrait;
        impressao.FitToPages(1, 0);                                  // 1 página de largura, as de altura que forem precisas
        impressao.SetRowsToRepeatAtTop(1, linhaCabecalho);           // título e cabeçalho em todas as páginas
        impressao.Margins.Left = 0.4;
        impressao.Margins.Right = 0.4;
        impressao.Margins.Top = 0.6;
        impressao.Margins.Bottom = 0.7;
        impressao.CenterHorizontally = true;

        var rodape = impressao.Footer.Right;
        rodape.AddText("Página ");
        rodape.AddText(XLHFPredefinedText.PageNumber);
        rodape.AddText(" de ");
        rodape.AddText(XLHFPredefinedText.NumberOfPages);

        livro.SaveAs(caminho);
    }

    private static void Escrever(IXLWorksheet folha, int linha, object?[] valores, bool negrito)
    {
        for (var j = 0; j < valores.Length; j++)
        {
            var celula = folha.Cell(linha, j + 1);

            switch (valores[j])
            {
                case Balao b:
                    {
                        var (fundo, _, texto) = Paleta.DoBalao(b.Variante);
                        celula.Value = b.Texto;
                        celula.Style.Fill.BackgroundColor = XLColor.FromHtml(fundo);
                        celula.Style.Font.FontColor = XLColor.FromHtml(texto);
                        celula.Style.Font.Bold = true;
                        celula.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                        break;
                    }
                case Colorido c:
                    Valor(celula, c.Valor);
                    celula.Style.Font.FontColor = XLColor.FromHtml(c.Cor);
                    break;
                default:
                    Valor(celula, valores[j]);
                    break;
            }

            if (negrito) celula.Style.Font.Bold = true;
        }
    }

    private static void Valor(IXLCell celula, object? valor)
    {
        switch (valor)
        {
            case null:
                break;
            case decimal d:
                celula.Value = d;
                celula.Style.NumberFormat.Format = "#,##0.00 \"€\"";
                break;
            case DateOnly d:
                celula.Value = d.ToDateTime(TimeOnly.MinValue);
                celula.Style.NumberFormat.Format = "dd/mm/yyyy";
                break;
            case int n:
                celula.Value = n;
                break;
            default:
                celula.Value = Convert.ToString(valor) ?? "";
                break;
        }
    }

    // Os nomes das folhas têm no máximo 31 caracteres e não aceitam alguns símbolos.
    private static string NomeFolha(string titulo)
    {
        var limpo = new string(titulo.Where(c => !"[]:*?/\\".Contains(c)).ToArray());
        return limpo.Length > 31 ? limpo[..31] : limpo;
    }
}