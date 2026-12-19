using System.Globalization;
using System.IO;

namespace Gdrc.Desktop.Relatorios;

public record Coluna(string Titulo, float Peso = 1, bool Direita = false);

/// <summary>
/// Um relatório é só uma tabela. As células guardam valores verdadeiros
/// (decimal, DateOnly, int, texto): o PDF formata-os e o Excel guarda-os como números e datas.
/// </summary>
public class RelatorioTabela
{
    public string Titulo { get; init; } = "";
    public string Subtitulo { get; init; } = "";
    public List<Coluna> Colunas { get; init; } = new();
    public List<object?[]> Linhas { get; } = new();
    public object?[]? Totais { get; set; }

    /// <summary>Com muitas colunas o PDF fica na horizontal.</summary>
    public bool Horizontal => Colunas.Count >= 7;
}

public static class Formato
{
    public static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-PT");

    public static string Texto(object? valor) => valor switch
    {
        null => "",
        decimal d => d.ToString("C2", Pt),
        DateOnly d => d.ToString("dd/MM/yyyy", Pt),
        _ => Convert.ToString(valor, Pt) ?? ""
    };

    public static string NomeFicheiro(string texto) =>
        string.Concat(texto.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '-' : c));
}