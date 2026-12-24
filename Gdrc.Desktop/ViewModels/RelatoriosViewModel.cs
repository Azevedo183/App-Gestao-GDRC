using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gdrc.Core;
using Gdrc.Desktop.Relatorios;
using MaterialDesignThemes.Wpf;
using Microsoft.EntityFrameworkCore;

namespace Gdrc.Desktop.ViewModels;

public record RelatorioCartao(string Titulo, string Descricao, PackIconKind Icone, string Cor, string Codigo)
{
    public string ParametroPdf => $"{Codigo}|pdf";
    public string ParametroExcel => $"{Codigo}|xlsx";
}

public record RelatorioGuardado(string Nome, string Caminho, DateTime Data, string Tamanho, string Tipo, string TipoPill);

public partial class RelatoriosViewModel : ObservableObject
{
    [ObservableProperty] private DateTime? _de = new DateTime(DateTime.Today.Year, 1, 1);
    [ObservableProperty] private DateTime? _ate = DateTime.Today;
    [ObservableProperty] private ContaOpcao? _contaSelecionada;
    [ObservableProperty] private string _capaEscolhida = "Todas";
    [ObservableProperty] private bool _apenasAtivos = true;
    [ObservableProperty] private string _erro = "";
    [ObservableProperty] private string _mensagem = "";

    public string[] Capas { get; } = { "Todas", "Grupo", "Bar" };
    public ObservableCollection<ContaOpcao> Contas { get; } = new();
    public ObservableCollection<RelatorioGuardado> Guardados { get; } = new();

    public ObservableCollection<RelatorioCartao> Cartoes { get; } = new()
    {
        new("Lista de Sócios", "Todos os sócios com número, cartão, contacto e situação das quotas.",
            PackIconKind.AccountGroup, "#F59E0B", "ListaSocios"),
        new("Sócios (resumo)", "Todos os sócios só com número, nome, estado, cartão e situação.",
            PackIconKind.FormatListBulleted, "#3F51B5", "ListaSimples"),
        new("Sócios em Dívida", "Quem tem quotas por pagar, com contactos, para avisos e cobranças.",
            PackIconKind.CurrencyEur, "#1976D2", "SociosEmDivida"),
        new("Livro de Quotas", "Pagamentos de quotas no período, para o livro próprio das quotas.",
            PackIconKind.BookOpenVariant, "#8E24AA", "LivroQuotas"),
        new("Mapa de Caixa", "Movimentos da conta no período, com saldo anterior e saldo corrido.",
            PackIconKind.TableLarge, "#10B981", "MapaCaixa"),
        new("Livro de Caixa (sem quotas)", "Como o mapa de caixa, mas sem quotas: para passar para os livros físicos.",
            PackIconKind.BookOutline, "#0E9AA7", "LivroCaixa"),
        new("Despesas por Capa", "Faturas por capa, ano e número, para conferir o arquivo físico.",
            PackIconKind.ReceiptTextOutline, "#D32F2F", "DespesasPorCapa")
    };

    public RelatoriosViewModel()
    {
        using (var db = App.AbrirDb())
        {
            foreach (var c in db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome))
                Contas.Add(new ContaOpcao(c.Id, c.Nome));
        }
        ContaSelecionada = Contas.FirstOrDefault();
        CarregarGuardados();
    }

    /// <summary>O parâmetro tem a forma "Relatorio|formato", por exemplo "MapaCaixa|pdf".</summary>
    [RelayCommand]
    private void Gerar(string pedido)
    {
        Erro = "";
        Mensagem = "";

        var partes = pedido.Split('|');
        var tipo = partes[0];
        var formato = partes[1];

        var usaPeriodo = tipo is "MapaCaixa" or "LivroCaixa" or "DespesasPorCapa" or "LivroQuotas";
        var usaConta = tipo is "MapaCaixa" or "LivroCaixa";

        if (usaPeriodo)
        {
            if (De is null || Ate is null) { Erro = "Indica o período (De e Até)."; return; }
            if (De > Ate) { Erro = "A data inicial é posterior à data final."; return; }
        }
        if (usaConta && ContaSelecionada is null)
        {
            Erro = "Escolhe a conta (se não houver contas, cria-as em Configurações).";
            return;
        }

        try
        {
            using var db = App.AbrirDb();
            var de = De is null ? default : DateOnly.FromDateTime(De.Value);
            var ate = Ate is null ? default : DateOnly.FromDateTime(Ate.Value);

            RelatorioTabela relatorio = tipo switch
            {
                "ListaSocios" => Construtores.ListaSocios(db, ApenasAtivos),
                "ListaSimples" => Construtores.ListaSimplesSocios(db),
                "SociosEmDivida" => Construtores.SociosEmDivida(db),
                "LivroQuotas" => Construtores.LivroQuotas(db, de, ate),
                "MapaCaixa" => Construtores.MapaCaixa(db, ContaSelecionada!.Id, de, ate),
                "LivroCaixa" => Construtores.MapaCaixa(db, ContaSelecionada!.Id, de, ate, incluirQuotas: false),
                "DespesasPorCapa" => Construtores.DespesasPorCapa(db,
                    CapaEscolhida == "Todas" ? null : Enum.Parse<CapaArquivo>(CapaEscolhida), de, ate),
                _ => throw new ArgumentException($"Relatório desconhecido: {tipo}")
            };

            // Guarda sempre na pasta da aplicação, sem perguntar onde
            Directory.CreateDirectory(App.PastaRelatorios);
            var caminho = CaminhoLivre(App.PastaRelatorios,
                $"{Formato.NomeFicheiro(relatorio.Titulo)} {DateTime.Now:yyyy-MM-dd HH-mm}",
                formato == "pdf" ? ".pdf" : ".xlsx");

            if (formato == "pdf") ExportadorPdf.Gerar(relatorio, caminho);
            else ExportadorExcel.Gerar(relatorio, caminho);

            Mensagem = $"Guardado em «Relatórios guardados»: {Path.GetFileName(caminho)}";
            CarregarGuardados();
            Process.Start(new ProcessStartInfo(caminho) { UseShellExecute = true });
        }
        catch (IOException ex)
        {
            Erro = "Não foi possível gravar o ficheiro. " + ex.Message;
        }
        catch (Exception ex)
        {
            Erro = ex.Message;
        }
    }

    // ---------- relatórios guardados ----------

    private static string CaminhoLivre(string pasta, string nomeBase, string extensao)
    {
        var caminho = Path.Combine(pasta, nomeBase + extensao);
        for (var i = 2; File.Exists(caminho); i++)
            caminho = Path.Combine(pasta, $"{nomeBase} ({i}){extensao}");
        return caminho;
    }

    private static string Tamanho(long bytes) =>
        bytes < 1024 * 1024 ? $"{Math.Max(1, bytes / 1024)} KB" : $"{bytes / 1048576.0:0.0} MB";

    private void CarregarGuardados()
    {
        Guardados.Clear();
        if (!Directory.Exists(App.PastaRelatorios)) return;

        var ficheiros = new DirectoryInfo(App.PastaRelatorios).GetFiles()
            .Where(f => f.Extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase) ||
                        f.Extension.Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(f => f.LastWriteTime)
            .Take(50);

        foreach (var f in ficheiros)
        {
            var pdf = f.Extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase);
            Guardados.Add(new RelatorioGuardado(Path.GetFileNameWithoutExtension(f.Name), f.FullName,
                f.LastWriteTime, Tamanho(f.Length), pdf ? "PDF" : "Excel", pdf ? "active" : "ok"));
        }
    }

    [RelayCommand]
    private void AbrirGuardado(RelatorioGuardado? relatorio)
    {
        if (relatorio is null) return;
        try
        {
            Process.Start(new ProcessStartInfo(relatorio.Caminho) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Erro = "Não foi possível abrir o ficheiro: " + ex.Message;
        }
    }

    [RelayCommand]
    private void ApagarGuardado(RelatorioGuardado? relatorio)
    {
        if (relatorio is null) return;

        var resposta = MessageBox.Show($"Apagar «{relatorio.Nome}»?\n\nO relatório pode ser gerado de novo quando for preciso.",
            "Apagar relatório", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (resposta != MessageBoxResult.Yes) return;

        try
        {
            File.Delete(relatorio.Caminho);
        }
        catch (Exception ex)
        {
            Erro = "Não foi possível apagar (está aberto noutro programa?). " + ex.Message;
        }
        CarregarGuardados();
    }

    [RelayCommand]
    private void AbrirPasta()
    {
        Directory.CreateDirectory(App.PastaRelatorios);
        Process.Start(new ProcessStartInfo(App.PastaRelatorios) { UseShellExecute = true });
    }
}