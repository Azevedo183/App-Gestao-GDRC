using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gdrc.Core;
using Gdrc.Data;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.Windows.Controls;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Gdrc.Desktop.ViewModels;

public record PagamentoFicha(DateOnly Data, decimal Valor, string Ano, string Conta, string? Observacoes);

public partial class FichaSocioViewModel : ObservableObject
{
    private readonly int _id;
    private readonly Action _voltar;

    [ObservableProperty] private string _nome = "";
    [ObservableProperty] private string _numero = "";
    [ObservableProperty] private string _estado = "";
    [ObservableProperty] private string _anoEntrada = "";
    [ObservableProperty] private string _telemovel = "";
    [ObservableProperty] private string _email = "";
    [ObservableProperty] private string _morada = "";
    [ObservableProperty] private string _observacoes = "";
    [ObservableProperty] private string _cartaoTexto = "";

    [ObservableProperty] private string _devido = "—";
    [ObservableProperty] private string _pago = "—";
    [ObservableProperty] private string _divida = "—";
    [ObservableProperty] private string _situacao = "";
    [ObservableProperty] private bool _emDivida;
    [ObservableProperty] private string _aviso = "";
    [ObservableProperty] private string _estadoPill = "neutral";
    [ObservableProperty] private string _cartaoPill = "neutral";
    [ObservableProperty] private string _situacaoPill = "neutral";

    public ObservableCollection<PagamentoFicha> Pagamentos { get; } = new();

    public FichaSocioViewModel(int id, Action voltar)
    {
        _id = id;
        _voltar = voltar;
        Carregar();
    }

    private static string Ou(string? s) => string.IsNullOrWhiteSpace(s) ? "—" : s;

    private void Carregar()
    {
        using var db = App.AbrirDb();
        var s = db.Socios.AsNoTracking().First(x => x.Id == _id);

        Nome = s.Nome;
        Numero = s.Numero.ToString();
        Estado = s.Estado == EstadoSocio.Ativo ? "Ativo" : "Inativo";
        AnoEntrada = s.AnoEntrada.ToString();
        Telemovel = Ou(s.Telemovel);
        Email = Ou(s.Email);
        Morada = Ou(s.Morada);
        Observacoes = Ou(s.Observacoes);
        CartaoTexto = s.Cartao == EstadoCartao.Entregue ? "Entregue" : "Pendente";
        EstadoPill = s.Estado == EstadoSocio.Ativo ? "active" : "neutral";
        CartaoPill = s.Cartao == EstadoCartao.Entregue ? "ok" : "pending";

        Pagamentos.Clear();
        var movimentos = db.Movimentos.AsNoTracking().Include(m => m.Conta)
            .Where(m => m.SocioId == _id && m.Tipo == TipoMovimento.Quota)
            .ToList()
            .OrderByDescending(m => m.Data);
        foreach (var m in movimentos)
            Pagamentos.Add(new PagamentoFicha(m.Data, m.Valor, m.AnoQuota?.ToString() ?? "Adiantamento",
                m.Conta.Nome, m.Observacoes));

        try
        {
            var p = ConsultasSocios.Posicoes(db, DateTime.Today.Year).First(x => x.Socio.Id == _id).Posicao;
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
    private void Voltar() => _voltar();

    [RelayCommand]
    private async Task EditarAsync()
    {
        if (await Dialogos.MostrarAsync(new SocioFormViewModel(_id))) Carregar();
    }

    [RelayCommand]
    private async Task RegistarQuotaAsync()
    {
        if (await Dialogos.MostrarAsync(new QuotaFormViewModel(_id))) Carregar();
    }

    [RelayCommand]
    private void AlternarCartao()
    {
        using (var db = App.AbrirDb())
        {
            var s = db.Socios.First(x => x.Id == _id);
            s.Cartao = s.Cartao == EstadoCartao.Entregue ? EstadoCartao.Pendente : EstadoCartao.Entregue;
            db.SaveChanges();
        }
        Carregar();
    }
}