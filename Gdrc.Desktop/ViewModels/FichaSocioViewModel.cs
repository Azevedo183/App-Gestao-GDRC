using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gdrc.Core;
using Gdrc.Data;
using Gdrc.Desktop.Relatorios;
using Microsoft.EntityFrameworkCore;

namespace Gdrc.Desktop.ViewModels;

public record PagamentoFicha(int Id, DateOnly Data, decimal Valor, string Ano, string Conta, string? Observacoes);

public partial class FichaSocioViewModel : ObservableObject
{
    private readonly int _id;

    [ObservableProperty] private string _nome = "";
    [ObservableProperty] private string _resumo = "";
    [ObservableProperty] private string _estado = "";
    [ObservableProperty] private string _telemovel = "";
    [ObservableProperty] private string _email = "";
    [ObservableProperty] private string _morada = "";
    [ObservableProperty] private string _observacoes = "";
    [ObservableProperty] private string _cartaoTexto = "";
    [ObservableProperty] private string _modalidade = "—";

    [ObservableProperty] private string _estadoPill = "neutral";
    [ObservableProperty] private string _cartaoPill = "neutral";
    [ObservableProperty] private string _situacaoPill = "neutral";

    [ObservableProperty] private string _devido = "—";
    [ObservableProperty] private string _pago = "—";
    [ObservableProperty] private string _divida = "—";
    [ObservableProperty] private string _situacao = "";
    [ObservableProperty] private bool _emDivida;
    [ObservableProperty] private string _aviso = "";
    [ObservableProperty] private bool _podeAlterarCartao;

    public ObservableCollection<PagamentoFicha> Pagamentos { get; } = new();

    public FichaSocioViewModel(int id, Action value)
    {
        _id = id;
        Carregar();
    }

    private static string Ou(string? s) => string.IsNullOrWhiteSpace(s) ? "—" : s;

    private void Carregar()
    {
        using var db = App.AbrirDb();
        var s = db.Socios.AsNoTracking().First(x => x.Id == _id);

        Nome = s.Nome;
        Resumo = s.DataInscricao is DateOnly d
        ? $"Sócio nº {s.Numero} · inscrito em {d:dd/MM/yyyy}"
        : $"Sócio nº {s.Numero} · entrou em {s.AnoEntrada}";
        Estado = s.Estado == EstadoSocio.Ativo ? "Ativo" : "Inativo";
        EstadoPill = s.Estado == EstadoSocio.Ativo ? "active" : "neutral";
        Telemovel = Ou(s.Telemovel);
        Email = Ou(s.Email);
        Morada = Ou(s.Morada);
        Observacoes = Ou(s.Observacoes);
        var ativo = s.Estado == EstadoSocio.Ativo;
        PodeAlterarCartao = ativo;
        CartaoTexto = !ativo ? "—" : s.Cartao == EstadoCartao.Entregue ? "Entregue" : "Pendente";
        CartaoPill = !ativo ? "neutral" : s.Cartao == EstadoCartao.Entregue ? "ok" : "pending";

        Pagamentos.Clear();
        var movimentos = db.Movimentos.AsNoTracking().Include(m => m.Conta)
            .Where(m => m.SocioId == _id && m.Tipo == TipoMovimento.Quota)
            .ToList()
            .OrderByDescending(m => m.Data)
            .ThenByDescending(m => m.Id);
        foreach (var m in movimentos)
            Pagamentos.Add(new PagamentoFicha(m.Id, m.Data, m.Valor, m.AnoQuota?.ToString() ?? "Adiantamento",
                m.Conta.Nome, m.Observacoes));

        try
        {
            var pos = ConsultasSocios.Posicoes(db, DateTime.Today.Year).First(x => x.Socio.Id == _id);
            var p = pos.Posicao;
            Modalidade = pos.Modalidade == ModalidadePagamento.Mensal
                ? $"Mensal ({ConsultasSocios.ValorMensal(db, DateTime.Today.Year):C2} por mês)"
                : "Anual";
            Devido = p.Devido.ToString("C2");
            Pago = p.Pago.ToString("C2");
            Divida = p.Divida.ToString("C2");
            Situacao = Textos.Situacao(p.Situacao);
            EmDivida = p.Situacao == SituacaoQuotas.EmDivida;
            SituacaoPill = p.Situacao switch
            {
                SituacaoQuotas.EmDivida => "debt",
                SituacaoQuotas.Credito => "active",
                SituacaoQuotas.EmDia => "ok",
                _ => "neutral"
            };
            Aviso = "";
        }
        catch (InvalidOperationException ex)   // quotas ainda não definidas
        {
            Aviso = ex.Message + " Define-o em Configurações.";
        }
    }

    [RelayCommand]
    private void AlternarCartao()
    {
        if (!PodeAlterarCartao) return;
        using (var db = App.AbrirDb())
        {
            var s = db.Socios.First(x => x.Id == _id);
            s.Cartao = s.Cartao == EstadoCartao.Entregue ? EstadoCartao.Pendente : EstadoCartao.Entregue;
            db.SaveChanges();
        }
        Carregar();
    }

    [RelayCommand]
    private void GerarRecibo(PagamentoFicha? pagamento)
    {
        if (pagamento is null) return;
        try
        {
            using var db = App.AbrirDb();
            Recibos.Abrir(db, pagamento.Id);
        }
        catch (Exception ex)
        {
            Aviso = "Não foi possível gerar o recibo: " + ex.Message;
        }
    }
}