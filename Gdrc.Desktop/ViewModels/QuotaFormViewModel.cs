using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using Gdrc.Core;
using Gdrc.Data;
using Gdrc.Desktop.Relatorios;
using Microsoft.EntityFrameworkCore;

namespace Gdrc.Desktop.ViewModels;

public partial class QuotaFormViewModel : ObservableObject, IFormularioDialogo
{
    private readonly List<SocioOpcao> _socios;
    private readonly int? _movimentoId;

    /// <summary>False quando o sócio já vem escolhido (lista ou ficha).</summary>
    public bool PodePesquisar { get; }

    public string Titulo { get; }
    public string TextoBotao { get; }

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

    /// <param name="socioId">Sócio já escolhido (lista ou ficha).</param>
    /// <param name="movimentoId">Se indicado, edita esse pagamento em vez de registar um novo.</param>
    public QuotaFormViewModel(int? socioId = null, int? movimentoId = null)
    {
        _movimentoId = movimentoId;
        Titulo = movimentoId is null ? "Registar pagamento de quota" : "Editar pagamento de quota";
        TextoBotao = movimentoId is null ? "Registar pagamento" : "Guardar alterações";

        using var db = App.AbrirDb();

        foreach (var c in db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome))
            Contas.Add(new ContaOpcao(c.Id, c.Nome));
        ContaSelecionada = Contas.FirstOrDefault(c => c.Nome.Contains("Bar", StringComparison.OrdinalIgnoreCase))
                           ?? Contas.FirstOrDefault();

        _socios = db.Socios.AsNoTracking().ToList()
            .OrderBy(s => s.Numero)
            .Select(s => new SocioOpcao(s.Id, s.Numero, s.Nome))
            .ToList();

        // Na edição pode-se trocar de sócio; vindo da lista ou da ficha o sócio já está escolhido
        PodePesquisar = socioId is null || movimentoId is not null;

        if (movimentoId is int mid)
        {
            var m = db.Movimentos.AsNoTracking().First(x => x.Id == mid && x.Tipo == TipoMovimento.Quota);
            Escolher(_socios.First(s => s.Id == m.SocioId), db);

            // Os valores do próprio pagamento ganham à sugestão
            Data = m.Data.ToDateTime(TimeOnly.MinValue);
            Valor = m.Valor.ToString("0.##", CultureInfo.CurrentCulture);
            AnoReferencia = m.AnoQuota?.ToString() ?? "";
            ContaSelecionada = Contas.FirstOrDefault(c => c.Id == m.ContaId) ?? ContaSelecionada;
            Meio = m.Meio ?? MeioPagamento.Dinheiro;
            Observacoes = m.Observacoes ?? "";
        }
        else if (socioId is int id)
        {
            Escolher(_socios.First(s => s.Id == id), db);
        }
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
        var pesquisa = value.Trim();
        if (pesquisa != "")
        {
            var encontrados = _socios
                .Where(s => Textos.Corresponde(s.Nome, pesquisa) || s.Numero.ToString() == pesquisa)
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
            var ano = DateTime.Today.Year;
            var pos = ConsultasSocios.Posicoes(db, ano).First(x => x.Socio.Id == socio.Id);
            var mensal = pos.Modalidade == ModalidadePagamento.Mensal;

            InfoSocio = $"Sócio nº {socio.Numero} — {socio.Nome} · {(mensal ? "mensal" : "anual")} · {Textos.Descrever(pos.Posicao)}";

            // Sugere o valor em dívida; a um sócio mensal sem dívida, sugere um mês de quota
            Valor = pos.Posicao.Divida > 0
                ? pos.Posicao.Divida.ToString("0.##", CultureInfo.CurrentCulture)
                : mensal ? ConsultasSocios.ValorMensal(db, ano).ToString("0.##", CultureInfo.CurrentCulture) : "";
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
        var data = DateOnly.FromDateTime(Data.Value);
        var descricao = ano is null ? $"Quota — {socio.Nome}" : $"Quota {ano} — {socio.Nome}";
        var observacoes = string.IsNullOrWhiteSpace(Observacoes) ? null : Observacoes.Trim();

        // ----- Editar um pagamento existente -----
        if (_movimentoId is int mid)
        {
            var m = db.Movimentos.First(x => x.Id == mid && x.Tipo == TipoMovimento.Quota);

            if (m.NumeroRecibo is not null)
            {
                var resposta = MessageBox.Show(
                    $"Este pagamento já tem o recibo nº {m.AnoRecibo}/{m.NumeroRecibo:0000}.\n\n" +
                    "Se alterares os dados, o recibo passa a mostrá-los quando for reimpresso. Continuar?",
                    "Recibo já emitido", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (resposta != MessageBoxResult.Yes)
                {
                    Erro = "Alteração cancelada.";
                    return false;
                }
            }

            m.SocioId = socio.Id;
            m.ContaId = ContaSelecionada.Id;
            m.Data = data;
            m.Valor = valor;
            m.Descricao = descricao;
            m.Meio = Meio;
            m.AnoQuota = ano;
            m.Observacoes = observacoes;
            db.SaveChanges();
            return true;
        }

        // ----- Registar um pagamento novo -----
        var movimento = new Movimento
        {
            ContaId = ContaSelecionada.Id,
            Data = data,
            Tipo = TipoMovimento.Quota,
            Valor = valor,
            Descricao = descricao,
            Meio = Meio,
            SocioId = socio.Id,
            AnoQuota = ano,
            Observacoes = observacoes
        };
        db.Movimentos.Add(movimento);
        db.SaveChanges();

        var imprimir = MessageBox.Show(
            $"Pagamento registado.\n\nImprimir o recibo de {valor:C2} de {socio.Nome}?",
            "Recibo", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (imprimir == MessageBoxResult.Yes)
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