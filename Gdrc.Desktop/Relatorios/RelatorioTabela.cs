using System.Globalization;
using System.IO;

namespace Gdrc.Desktop.Relatorios;

public record Coluna(string Titulo, float Peso = 1, bool Direita = false);

/// <summary>Texto dentro de um "balão" colorido, como nas tabelas da aplicação.
/// Variantes: active (azul), ok (verde), pending (âmbar), debt (vermelho), neutral (cinzento).</summary>
public record Balao(string Texto, string Variante);

/// <summary>Valor (número, data ou texto) mostrado com uma cor de texto.</summary>
public record Colorido(object? Valor, string Cor);

public static class Paleta
{
    public const string Verde = "#2E7D32";
    public const string Vermelho = "#C62828";

    public static (string Fundo, string Borda, string Texto) DoBalao(string variante) => variante switch
    {
        "active" => ("#E3F2FD", "#BBDEFB", "#1565C0"),
        "ok" => ("#E8F5E9", "#C8E6C9", "#2E7D32"),
        "pending" => ("#FFF8E1", "#FDE68A", "#B45309"),
        "debt" => ("#FFEBEE", "#FFCDD2", "#C62828"),
        _ => ("#F1F5F9", "#E2E8F0", "#334155")
    };
}

/// <summary>
/// Um relatório é só uma tabela. As células guardam valores verdadeiros (decimal, DateOnly, int, texto),
/// ou um Balao / Colorido quando precisam de cor.
/// </summary>
public class RelatorioTabela
{
    public string Titulo { get; init; } = "";
    public string Subtitulo { get; init; } = "";
    public List<Coluna> Colunas { get; init; } = new();
    public List<object?[]> Linhas { get; } = new();
    public object?[]? Totais { get; set; }

    /// <summary>Com muitas colunas fica na horizontal.</summary>
    public bool Horizontal => Colunas.Count >= 7;
}

public static class Formato
{
    public static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-PT");

    /// <summary>Tira o balão ou a cor e devolve o valor que lá está dentro.</summary>
    public static object? Simples(object? valor) => valor switch
    {
        Balao b => b.Texto,
        Colorido c => Simples(c.Valor),
        _ => valor
    };

    public static string Texto(object? valor) => Simples(valor) switch
    {
        null => "",
        decimal d => d.ToString("C2", Pt),
        DateOnly d => d.ToString("dd/MM/yyyy", Pt),
        var v => Convert.ToString(v, Pt) ?? ""
    };

    public static string NomeFicheiro(string texto) =>
        string.Concat(texto.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '-' : c));
}