using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Gdrc.Core;
using Gdrc.Data;
using System.Windows;
using Gdrc.Desktop.Relatorios;
using Microsoft.EntityFrameworkCore;

namespace Gdrc.Desktop.ViewModels;

public partial class QuotaFormViewModel : ObservableObject, IFormularioDialogo
{
    private readonly List<SocioOpcao> _socios;

    /// <summary>False quando o sócio já vem escolhido (lista ou ficha).</summary>
    public bool PodePesquisar { get; }

    [ObservableProperty] private string _pesquisa = "";
    [ObservableProperty] private SocioOpcao? _socioEscolhido;
    [ObservableProperty] private SocioOpcao? _resultadoSelecionado;
    [ObservableProperty] private bool _mostrarResultados;
    [ObservableProperty] private string _infoSocio = "";

    [ObservableProperty] private DateTime? _data = DateTime.Today;
    [ObservableProperty] private string _valor = "";
    [ObservableProperty] private string _anoReferencia = DateTime.Today.Year.ToString();
    [ObservableProperty] private ContaOpcao? _contaSelecionada;
    [ObservableProperty] private MeioPagamento _meio = MeioPagamento.Dinheiro;
    [ObservableProperty] private string _observacoes = "";
    [ObservableProperty] private string _erro = "";

    public MeioPagamento[] Meios { get; } = Enum.GetValues<MeioPagamento>();
    public ObservableCollection<ContaOpcao> Contas { get; } = new();
    public ObservableCollection<SocioOpcao> Resultados { get; } = new();

    public QuotaFormViewModel(int? socioId = null)
    {
        using var db = App.AbrirDb();

        foreach (var c in db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome))
            Contas.Add(new ContaOpcao(c.Id, c.Nome));
        ContaSelecionada = Contas.FirstOrDefault(c => c.Nome.Contains("Bar", StringComparison.OrdinalIgnoreCase))
                           ?? Contas.FirstOrDefault();

        _socios = db.Socios.AsNoTracking().ToList()
            .OrderBy(s => s.Numero)
            .Select(s => new SocioOpcao(s.Id, s.Numero, s.Nome))
            .ToList();

        PodePesquisar = socioId is null;
        if (socioId is int id)
            Escolher(_socios.First(s => s.Id == id), db);
    }

    // ---------- pesquisa do sócio ----------

    partial void OnPesquisaChanged(string value)
    {
        if (SocioEscolhido is not null)
        {
            if (value == SocioEscolhido.ToString()) return;   // é o texto do próprio sócio escolhido
            SocioEscolhido = null;                            // começou a escrever outra pesquisa
            InfoSocio = "";
        }

        Resultados.Clear();
        var termo = Textos.Normalizar(value.Trim());
        if (termo != "")
        {
            var encontrados = _socios
                .Where(s => Textos.Normalizar(s.Nome).Contains(termo) || s.Numero.ToString() == termo)
                .Take(8);
            foreach (var s in encontrados) Resultados.Add(s);
        }
        MostrarResultados = Resultados.Count > 0;
    }

    partial void OnResultadoSelecionadoChanged(SocioOpcao? value)
    {
        if (value is null) return;
        using var db = App.AbrirDb();
        Escolher(value, db);
    }

    private void Escolher(SocioOpcao socio, GdrcDbContext db)
    {
        SocioEscolhido = socio;
        if (PodePesquisar) Pesquisa = socio.ToString();
        Resultados.Clear();
        MostrarResultados = false;
        ResultadoSelecionado = null;

        try
        {
            var p = ConsultasSocios.Posicoes(db, DateTime.Today.Year)
                .First(x => x.Socio.Id == socio.Id).Posicao;
            InfoSocio = $"Sócio nº {socio.Numero} — {socio.Nome} · {Textos.Descrever(p)}";
            Valor = p.Divida > 0 ? p.Divida.ToString("0.##") : "";   // sugere o valor em dívida
        }
        catch (InvalidOperationException)   // quotas ainda não definidas
        {
            InfoSocio = $"Sócio nº {socio.Numero} — {socio.Nome}";
        }
    }

    // ---------- guardar ----------

    public bool TentarGuardar()
    {
        Erro = "";

        if (SocioEscolhido is null)
        {
            Erro = "Escolhe primeiro o sócio (escreve o nome ou o número).";
            return false;
        }
        if (!decimal.TryParse(Valor, NumberStyles.Number, CultureInfo.CurrentCulture, out var valor) || valor <= 0)
        {
            Erro = "Valor inválido.";
            return false;
        }
        if (Data is null)
        {
            Erro = "Indica a data do pagamento.";
            return false;
        }
        if (ContaSelecionada is null)
        {
            Erro = "Escolhe a conta onde o dinheiro entrou (se não houver contas, cria-as em Configurações).";
            return false;
        }
        int? ano = int.TryParse(AnoReferencia, out var a) ? a : null;

        using var db = App.AbrirDb();
        var socio = db.Socios.First(s => s.Id == SocioEscolhido.Id);

        var movimento = new Movimento
        {
            ContaId = ContaSelecionada.Id,
            Data = DateOnly.FromDateTime(Data.Value),
            Tipo = TipoMovimento.Quota,
            Valor = valor,
            Descricao = ano is null ? $"Quota — {socio.Nome}" : $"Quota {ano} — {socio.Nome}",
            Meio = Meio,
            SocioId = socio.Id,
            AnoQuota = ano,
            Observacoes = string.IsNullOrWhiteSpace(Observacoes) ? null : Observacoes.Trim()
        };
        db.Movimentos.Add(movimento);
        db.SaveChanges();

        var resposta = MessageBox.Show(
            $"Pagamento registado.\n\nImprimir o recibo de {valor:C2} de {socio.Nome}?",
            "Recibo", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (resposta == MessageBoxResult.Yes)
        {
            try
            {
                Recibos.Abrir(db, movimento.Id);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Não foi possível gerar o recibo: " + ex.Message, "Recibo",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        return true;
    }
}