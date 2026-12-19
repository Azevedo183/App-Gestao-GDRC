using CommunityToolkit.Mvvm.ComponentModel;
using Gdrc.Core;
using Gdrc.Data;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.Globalization;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Gdrc.Desktop.ViewModels;

public partial class QuotaFormViewModel : ObservableObject, IFormularioDialogo
{
    private readonly int _socioId;

    public string Resumo { get; }

    [ObservableProperty] private DateTime? _data = DateTime.Today;
    [ObservableProperty] private string _valor = "";
    [ObservableProperty] private string _anoReferencia = DateTime.Today.Year.ToString();
    [ObservableProperty] private ContaOpcao? _contaSelecionada;
    [ObservableProperty] private MeioPagamento _meio = MeioPagamento.Dinheiro;
    [ObservableProperty] private string _observacoes = "";
    [ObservableProperty] private string _erro = "";

    public MeioPagamento[] Meios { get; } = Enum.GetValues<MeioPagamento>();
    public ObservableCollection<ContaOpcao> Contas { get; } = new();

    public QuotaFormViewModel(int socioId)
    {
        _socioId = socioId;

        using var db = App.AbrirDb();
        var socio = db.Socios.AsNoTracking().First(s => s.Id == socioId);

        var situacao = "";
        try
        {
            var p = ConsultasSocios.Posicoes(db, DateTime.Today.Year).First(x => x.Socio.Id == socioId).Posicao;
            situacao = " · " + Textos.Descrever(p);
            if (p.Divida > 0) Valor = p.Divida.ToString("0.##");   // sugere o valor em dívida
        }
        catch (InvalidOperationException) { }   // quotas ainda não definidas
        Resumo = $"Nº {socio.Numero} — {socio.Nome}{situacao}";

        foreach (var c in db.Contas.AsNoTracking().ToList().OrderBy(c => c.Nome))
            Contas.Add(new ContaOpcao(c.Id, c.Nome));
        ContaSelecionada = Contas.FirstOrDefault(c => c.Nome.Contains("Bar", StringComparison.OrdinalIgnoreCase))
                           ?? Contas.FirstOrDefault();
    }

    public bool TentarGuardar()
    {
        Erro = "";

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
        var socio = db.Socios.First(s => s.Id == _socioId);

        db.Movimentos.Add(new Movimento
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
        });
        db.SaveChanges();
        return true;
    }
}