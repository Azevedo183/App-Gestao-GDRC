using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gdrc.Core;
using Gdrc.Desktop.Relatorios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Gdrc.Desktop.ViewModels;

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

    public RelatoriosViewModel()
    {
        using var db = App.AbrirDb();
        foreach (var c in db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome))
            Contas.Add(new ContaOpcao(c.Id, c.Nome));
        ContaSelecionada = Contas.FirstOrDefault();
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

        if (tipo is "MapaCaixa" or "DespesasPorCapa")
        {
            if (De is null || Ate is null) { Erro = "Indica o período (De e Até)."; return; }
            if (De > Ate) { Erro = "A data inicial é posterior à data final."; return; }
        }
        if (tipo == "MapaCaixa" && ContaSelecionada is null)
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
                "SociosEmDivida" => Construtores.SociosEmDivida(db),
                "MapaCaixa" => Construtores.MapaCaixa(db, ContaSelecionada!.Id, de, ate),
                "DespesasPorCapa" => Construtores.DespesasPorCapa(db,
                    CapaEscolhida == "Todas" ? null : Enum.Parse<CapaArquivo>(CapaEscolhida), de, ate),
                _ => throw new ArgumentException($"Relatório desconhecido: {tipo}")
            };

            var dialogo = new SaveFileDialog
            {
                FileName = $"{Formato.NomeFicheiro(relatorio.Titulo)} {DateTime.Today:yyyy-MM-dd}",
                DefaultExt = formato == "pdf" ? ".pdf" : ".xlsx",
                Filter = formato == "pdf" ? "PDF (*.pdf)|*.pdf" : "Excel (*.xlsx)|*.xlsx"
            };
            if (dialogo.ShowDialog() != true) return;

            if (formato == "pdf") ExportadorPdf.Gerar(relatorio, dialogo.FileName);
            else ExportadorExcel.Gerar(relatorio, dialogo.FileName);

            Mensagem = $"Guardado em {dialogo.FileName}";
            Process.Start(new ProcessStartInfo(dialogo.FileName) { UseShellExecute = true });
        }
        catch (IOException ex)
        {
            Erro = "Não foi possível gravar o ficheiro (está aberto noutro programa?). " + ex.Message;
        }
        catch (Exception ex)
        {
            Erro = ex.Message;
        }
    }
}