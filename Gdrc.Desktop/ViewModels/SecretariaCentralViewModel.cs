using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gdrc.Core;
using Gdrc.Data;

namespace Gdrc.Desktop.ViewModels;

public partial class SecretariaCentralViewModel : ObservableObject
{
    private readonly Action<string> _navegar;
    private readonly Action<int> _abrirFicha;

    [ObservableProperty] private int _sociosAtivos;
    [ObservableProperty] private int _quotasEmAtraso;
    [ObservableProperty] private string _dividaTotal = "";
    [ObservableProperty] private int _ativosSemCartao;
    [ObservableProperty] private string _aviso = "";
    [ObservableProperty] private SocioLinha? _selecionado;

    public ObservableCollection<SocioLinha> EmDivida { get; } = new();

    public SecretariaCentralViewModel(Action<string> navegar, Action<int> abrirFicha)
    {
        _navegar = navegar;
        _abrirFicha = abrirFicha;
        Atualizar();
    }

    private void Atualizar()
    {
        Aviso = "";
        EmDivida.Clear();
        try
        {
            using var db = App.AbrirDb();
            var posicoes = ConsultasSocios.Posicoes(db, DateTime.Today.Year);

            var ativos = posicoes.Where(p => p.Socio.Estado == EstadoSocio.Ativo).ToList();
            SociosAtivos = ativos.Count;
            AtivosSemCartao = ativos.Count(p => p.Socio.Cartao == EstadoCartao.Pendente);

            var devedores = posicoes
                .Where(p => p.Posicao.Situacao == SituacaoQuotas.EmDivida)
                .OrderByDescending(p => p.Posicao.Divida)
                .ToList();
            QuotasEmAtraso = devedores.Count;
            DividaTotal = devedores.Sum(p => p.Posicao.Divida).ToString("C2");

            foreach (var p in devedores.Take(8))
                EmDivida.Add(new SocioLinha(p.Socio.Id, p.Socio.Numero, p.Socio.Nome, p.Socio.Estado.ToString(),
                    p.Socio.Cartao == EstadoCartao.Entregue ? "Entregue" : "Pendente",
                    p.Posicao.Devido, p.Posicao.Pago, p.Posicao.Divida, Textos.Situacao(p.Posicao.Situacao)));
        }
        catch (InvalidOperationException ex)   // quotas ainda não definidas
        {
            Aviso = ex.Message + " Define-o em Configurações.";
        }
    }

    [RelayCommand]
    private void IrPara(string destino) => _navegar(destino);

    [RelayCommand]
    private async Task NovoSocioAsync()
    {
        if (await Dialogos.MostrarAsync(new SocioFormViewModel())) Atualizar();
    }

    [RelayCommand]
    private void VerFicha(SocioLinha? linha)
    {
        if (linha is not null) _abrirFicha(linha.Id);
    }
}