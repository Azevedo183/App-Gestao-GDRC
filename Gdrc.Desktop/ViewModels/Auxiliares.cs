using System.Globalization;
using System.Text;
using Gdrc.Core;
using MaterialDesignThemes.Wpf;

namespace Gdrc.Desktop.ViewModels;

/// <summary>Formulário mostrado numa janela flutuante que sabe validar e gravar.</summary>
public interface IFormularioDialogo
{
    bool TentarGuardar();
}

public static class Dialogos
{
    /// <summary>Mostra o formulário. Devolve true se o utilizador guardou com sucesso.</summary>
    public static async Task<bool> MostrarAsync(IFormularioDialogo formulario)
    {
        var resultado = await DialogHost.Show(formulario, "Principal", (object _, DialogClosingEventArgs e) =>
        {
            // Ao carregar em Guardar valida e grava; se falhar, a janela fica aberta com a mensagem.
            if (Equals(e.Parameter, true) && !formulario.TentarGuardar())
                e.Cancel();
        });
        return Equals(resultado, true);
    }
    /// <summary>Mostra um pop-up que fecha com um texto ("editar", "quota", "fechar"…) em vez de true/false.</summary>
    public static async Task<object?> MostrarFichaAsync(object conteudo) =>
        await DialogHost.Show(conteudo, "Principal");
}

public static class Textos
{
    public static string Situacao(SituacaoQuotas s) => s switch
    {
        SituacaoQuotas.EmDia => "Em dia",
        SituacaoQuotas.EmDivida => "Em dívida",
        SituacaoQuotas.Credito => "Adiantado",
        _ => "—"
    };

    public static string Descrever(PosicaoQuotas p) => p.Situacao switch
    {
        SituacaoQuotas.EmDivida => $"em dívida {p.Divida:C2}",
        SituacaoQuotas.Credito => $"com {-p.Divida:C2} adiantados",
        SituacaoQuotas.EmDia => "em dia",
        _ => "sem quota a pagar (inativo)"
    };

    /// <summary>Minúsculas e sem acentos, para pesquisar "joao" e encontrar "João".</summary>
    public static string Normalizar(string s) =>
        new string(s.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .ToArray()).ToLowerInvariant();

    /// <summary>
    /// Verdadeiro se TODAS as palavras da pesquisa aparecem no texto, em qualquer ordem
    /// (sem distinguir maiúsculas nem acentos).
    public static bool Corresponde(string texto, string pesquisa)
    {
        var alvo = Normalizar(texto);
        return Normalizar(pesquisa)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .All(palavra => alvo.Contains(palavra));
    }

}

public record ContaOpcao(int Id, string Nome);

public record SocioOpcao(int Id, int Numero, string Nome)
{
    public override string ToString() => $"{Numero} — {Nome}";
}