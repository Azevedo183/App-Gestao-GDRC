using Amazon.S3;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gdrc.Core;
using Gdrc.Data;
using Gdrc.Desktop.Servicos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace Gdrc.Desktop.ViewModels;

public record QuotaLinha(int Ano, decimal Valor, decimal ValorMensal, int MesInicio)
{
    public string MensalTexto => ValorMensal > 0 ? ValorMensal.ToString("C2") : "—";
    public string InicioTexto => CultureInfo.GetCultureInfo("pt-PT").DateTimeFormat
        .GetMonthName(Math.Clamp(MesInicio, 1, 12));
}
public record ContaLinha(string Nome, decimal SaldoInicial, decimal SaldoAtual, bool Negativo = false);

public partial class DefinicoesViewModel : ObservableObject
{
    // Quotas
    [ObservableProperty] private string _novoAno = DateTime.Today.Year.ToString();
    [ObservableProperty] private string _novoValor = "";
    [ObservableProperty] private string _erro = "";
    public ObservableCollection<QuotaLinha> Quotas { get; } = new();

    [ObservableProperty] private string _novoValorMensal = "";
    [ObservableProperty] private string _novoMesInicio = "1";
    [ObservableProperty] private QuotaLinha? _quotaSelecionada;

    // Clicar numa linha da tabela preenche os campos, para editar esse ano
    partial void OnQuotaSelecionadaChanged(QuotaLinha? value)
    {
        if (value is null) return;
        NovoAno = value.Ano.ToString();
        NovoValor = value.Valor.ToString("0.##", CultureInfo.CurrentCulture);
        NovoValorMensal = value.ValorMensal > 0 ? value.ValorMensal.ToString("0.##", CultureInfo.CurrentCulture) : "";
        NovoMesInicio = value.MesInicio.ToString();
    }

    // Contas
    [ObservableProperty] private string _novaContaNome = "";
    [ObservableProperty] private string _novaContaSaldo = "0";
    [ObservableProperty] private string _erroConta = "";

    // Cópias de segurança
    [ObservableProperty] private string _pastaCopias = "";
    [ObservableProperty] private string _ultimaCopia = "";
    [ObservableProperty] private string _mensagemCopias = "";
    [ObservableProperty] private string _erroCopias = "";
    public ObservableCollection<ContaLinha> Contas { get; } = new();

    // Importação do Baserow
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ImportarCommand))]
    private string _pastaImportacao = "";

    // Atualizações da aplicação
    [ObservableProperty] private string _versaoAtual = "";
    [ObservableProperty] private string _estadoAtualizacao = "";
    [ObservableProperty] private int _progressoAtualizacao;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstalarAtualizacaoCommand))]
    private AtualizacaoDisponivel? _atualizacaoPendente;

    [ObservableProperty] private string _resultadoImportacao = "";
    [ObservableProperty] private string _erroImportacao = "";
    public DefinicoesViewModel()
    {
        CarregarQuotas();
        CarregarContas();
        CarregarCopias();
        VersaoAtual = Atualizacoes.VersaoAtual();
    }

    private void CarregarCopias()
    {
        PastaCopias = Copias.PastaCopias;
        var ultima = Copias.UltimaCopia();
        UltimaCopia = ultima is null ? "Ainda não há cópias." : $"Última cópia: {ultima:dd/MM/yyyy HH:mm}";
    }

    [RelayCommand]
    private void FazerCopia()
    {
        ErroCopias = "";
        MensagemCopias = "";
        try
        {
            var ficheiro = Copias.FazerCopia();
            MensagemCopias = $"Cópia criada: {Path.GetFileName(ficheiro)}";
        }
        catch (Exception ex)
        {
            ErroCopias = "Não foi possível fazer a cópia: " + ex.Message;
        }
        CarregarCopias();
    }

    [RelayCommand]
    private void EscolherPasta()
    {
        var dialogo = new OpenFolderDialog { Title = "Pasta para as cópias de segurança" };
        if (dialogo.ShowDialog() != true) return;

        Copias.Guardar(Copias.Ler() with { PastaCopias = dialogo.FolderName });
        ErroCopias = "";
        MensagemCopias = "Pasta atualizada. As próximas cópias vão para lá.";
        CarregarCopias();
    }

    [RelayCommand]
    private void AbrirPasta()
    {
        Directory.CreateDirectory(Copias.PastaCopias);
        Process.Start(new ProcessStartInfo(Copias.PastaCopias) { UseShellExecute = true });
    }

    [RelayCommand]
    private void Restaurar()
    {
        Directory.CreateDirectory(Copias.PastaCopias);
        var dialogo = new OpenFileDialog
        {
            Title = "Escolhe a cópia a restaurar",
            Filter = "Cópias de segurança (*.db)|*.db",
            InitialDirectory = Copias.PastaCopias
        };
        if (dialogo.ShowDialog() != true) return;

        var resposta = MessageBox.Show(
            "Restaurar esta cópia vai SUBSTITUIR todos os dados atuais (sócios, pagamentos, despesas…) pelos da cópia.\n\n" +
            "Antes de substituir, a app guarda uma cópia do que existe agora.\n\nContinuar?",
            "Restaurar cópia", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (resposta != MessageBoxResult.Yes) return;

        ErroCopias = "";
        try
        {
            Copias.Restaurar(dialogo.FileName);
            MensagemCopias = "Cópia restaurada. Os dados foram substituídos.";
            CarregarQuotas();
            CarregarContas();
        }
        catch (Exception ex)
        {
            ErroCopias = ex.Message;
        }
        CarregarCopias();
    }

    [RelayCommand]
    private async Task ProcurarAtualizacaoAsync()
    {
        AtualizacaoPendente = null;
        EstadoAtualizacao = "A procurar…";
        try
        {
            var nova = await Atualizacoes.ProcurarAsync();
            if (nova is null)
            {
                EstadoAtualizacao = Atualizacoes.Instalada
                    ? "Já tens a versão mais recente."
                    : "Esta é uma versão de desenvolvimento: as atualizações só funcionam na app instalada.";
                return;
            }
            AtualizacaoPendente = nova;
            EstadoAtualizacao = $"Há uma nova versão: {nova.Versao}.";
        }
        catch (Exception ex)
        {
            EstadoAtualizacao = "Não foi possível procurar atualizações (há ligação à internet?). " + ex.Message;
        }
    }

    private bool TemAtualizacao() => AtualizacaoPendente is not null;

    [RelayCommand(CanExecute = nameof(TemAtualizacao))]
    private async Task InstalarAtualizacaoAsync()
    {
        if (AtualizacaoPendente is null) return;
        try
        {
            EstadoAtualizacao = "A descarregar a atualização…";
            await Atualizacoes.InstalarAsync(AtualizacaoPendente, p => ProgressoAtualizacao = p);
            // Se tudo correr bem, a app reinicia e não chega a passar daqui.
        }
        catch (Exception ex)
        {
            EstadoAtualizacao = "A atualização falhou: " + ex.Message;
        }
    }

    private void CarregarQuotas()
    {
        Quotas.Clear();
        using var db = App.AbrirDb();
        foreach (var q in db.QuotasAnuais.AsNoTracking().ToList().OrderByDescending(q => q.Ano))
            Quotas.Add(new QuotaLinha(q.Ano, q.Valor, q.ValorMensal, q.MesInicio));
    }

    [RelayCommand]
    private void Definir()
    {
        Erro = "";
        if (!int.TryParse(NovoAno, out var ano) || ano < 2000 || ano > 2100)
        {
            Erro = "Ano inválido.";
            return;
        }
        if (!decimal.TryParse(NovoValor, NumberStyles.Number, CultureInfo.CurrentCulture, out var valor) || valor <= 0)
        {
            Erro = "Valor anual inválido (por exemplo 20 ou 12,50).";
            return;
        }

        decimal valorMensal = 0;
        if (!string.IsNullOrWhiteSpace(NovoValorMensal) &&
            (!decimal.TryParse(NovoValorMensal, NumberStyles.Number, CultureInfo.CurrentCulture, out valorMensal) || valorMensal < 0))
        {
            Erro = "Valor mensal inválido (por exemplo 2 ou 2,50).";
            return;
        }
        if (!int.TryParse(NovoMesInicio, out var mesInicio) || mesInicio < 1 || mesInicio > 12)
        {
            Erro = "Mês de início inválido (1 a 12).";
            return;
        }

        using var db = App.AbrirDb();
        var quota = db.QuotasAnuais.Find(ano);
        if (quota is null)
            db.QuotasAnuais.Add(new QuotaAnual { Ano = ano, Valor = valor, ValorMensal = valorMensal, MesInicio = mesInicio });
        else
        {
            quota.Valor = valor;
            quota.ValorMensal = valorMensal;
            quota.MesInicio = mesInicio;
        }
        db.SaveChanges();

        NovoValor = "";
        NovoValorMensal = "";
        NovoMesInicio = "1";
        CarregarQuotas();
    }

    private void CarregarContas()
    {
        Contas.Clear();
        using var db = App.AbrirDb();
        var movimentos = db.Movimentos.AsNoTracking().ToList();
        foreach (var c in db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome))
        {
            var saldo = c.SaldoInicial + movimentos.Where(m => m.ContaId == c.Id).Sum(m => m.Valor);
            Contas.Add(new ContaLinha(c.Nome, c.SaldoInicial, saldo, saldo < 0));
        }
    }

    [RelayCommand]
    private void AdicionarConta()
    {
        ErroConta = "";
        var nome = NovaContaNome.Trim();
        if (nome == "")
        {
            ErroConta = "Indica o nome da conta.";
            return;
        }
        if (!decimal.TryParse(NovaContaSaldo, NumberStyles.Number, CultureInfo.CurrentCulture, out var saldo))
        {
            ErroConta = "Saldo inicial inválido (por exemplo 0 ou 948,54).";
            return;
        }

        using var db = App.AbrirDb();
        if (db.Contas.Any(c => c.Nome.ToLower() == nome.ToLower()))
        {
            ErroConta = "Já existe uma conta com esse nome.";
            return;
        }

        db.Contas.Add(new Conta { Nome = nome, SaldoInicial = saldo });
        db.SaveChanges();

        NovaContaNome = "";
        NovaContaSaldo = "0";
        CarregarContas();
    }

    private static string Detalhe(Exception ex) =>
    ex.InnerException is null ? ex.Message : $"{ex.Message} {ex.InnerException.Message}";

    [RelayCommand]
    private void EscolherPastaImportacao()
    {
        var dialogo = new OpenFolderDialog { Title = "Pasta com os CSV exportados do Baserow" };
        if (dialogo.ShowDialog() != true) return;

        PastaImportacao = dialogo.FolderName;
        ErroImportacao = "";
    }

    private bool PodeImportar() => PastaImportacao != "";

    [RelayCommand(CanExecute = nameof(PodeImportar))]
    private void Importar()
    {
        ErroImportacao = "";
        ResultadoImportacao = "";
        try
        {
            using var db = App.AbrirDb();
            if (ImportadorBaserow.BaseTemDados(db))
            {
                ErroImportacao = "A base de dados já tem dados (por exemplo os de teste). " +
                                 "Para importar tens de começar com uma base vazia: usa \"Apagar todos os dados\" " +
                                 "(a app faz antes uma cópia de segurança).";
                return;
            }

            var relatorio = ImportadorBaserow.Importar(db, PastaImportacao);
            ResultadoImportacao = relatorio.ComoTexto();
            CarregarQuotas();
            CarregarContas();
        }
        catch (Exception ex)
        {
            ErroImportacao = "A importação falhou e nada foi gravado. " + Detalhe(ex);
        }
    }

    [RelayCommand]
    private void ApagarTudo()
    {
        var primeira = MessageBox.Show(
            "Vais APAGAR todos os dados da aplicação: sócios, pagamentos, despesas, fechos de bar, contas…\n\n" +
            "Antes de apagar, a app guarda uma cópia de segurança.\n\nContinuar?",
            "Apagar todos os dados", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (primeira != MessageBoxResult.Yes) return;

        var segunda = MessageBox.Show("Última confirmação: apagar tudo?",
            "Apagar todos os dados", MessageBoxButton.YesNo, MessageBoxImage.Stop);
        if (segunda != MessageBoxResult.Yes) return;

        ErroImportacao = "";
        try
        {
            var copia = Copias.FazerCopia("antes-de-apagar");
            using (var db = App.AbrirDb())
                ImportadorBaserow.ApagarTudo(db);

            ResultadoImportacao = $"Todos os dados foram apagados. Cópia de segurança: {Path.GetFileName(copia)}. " +
                                  "Já podes importar.";
            CarregarQuotas();
            CarregarContas();
        }
        catch (Exception ex)
        {
            ErroImportacao = "Não foi possível apagar: " + Detalhe(ex);
        }
    }

    [ObservableProperty] private string _r2Conta = "";
    [ObservableProperty] private string _r2IdChave = "";
    [ObservableProperty] private string _mensagemR2 = "";

    private void CarregarR2()
    {
        var c = ConfigR2.Ler();
        R2Conta = c?.Conta ?? "";
        R2IdChave = c?.IdChave ?? "";
    }

    [RelayCommand]
    private void GuardarR2(StackPanel painel)
    {
        var caixa = (PasswordBox)painel.FindName("CaixaSegredo");
        var caixaPassword = (PasswordBox)painel.FindName("CaixaPassword");
        var atual = ConfigR2.Ler();

        // caixa vazia = manter o que já estava guardado
        var segredo = caixa.Password != "" ? caixa.Password.Trim() : atual?.Segredo ?? "";
        var password = caixaPassword.Password != "" ? caixaPassword.Password : atual?.Password ?? "";

        if (R2Conta.Trim() == "" || R2IdChave.Trim() == "" || segredo == "" || password == "")
        {
            MensagemR2 = "Preenche os quatro campos.";
            return;
        }

        new ConfigR2(R2Conta.Trim(), R2IdChave.Trim(), segredo, password, atual?.Etag).Guardar();
        caixa.Clear();
        caixaPassword.Clear();
        MensagemR2 = "Configuração guardada.";
    }

    [RelayCommand]
    private async Task EnviarR2Async()
    {
        try
        {
            var c = ConfigR2.Ler();
            if (c is null) { MensagemR2 = "Guarda primeiro a configuração."; return; }

            MensagemR2 = "A enviar…";
            var r2 = new SincronizacaoR2(c.Conta, c.IdChave, c.Segredo, c.Password);
            var etag = await r2.EnviarAsync(c.Etag);
            (c with { Etag = etag }).Guardar();
            MensagemR2 = "Cópia enviada.";
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.PreconditionFailed)
        {
            MensagemR2 = "O ficheiro no R2 é diferente do último que este PC enviou.";
        }
        catch (Exception ex)
        {
            MensagemR2 = "Falhou: " + ex.Message;
        }
    }
}