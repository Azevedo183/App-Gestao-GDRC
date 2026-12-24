using CommunityToolkit.Mvvm.ComponentModel;
using Gdrc.Core;
using Gdrc.Desktop.Relatorios;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Gdrc.Desktop.ViewModels;

public partial class ReciboReceitaFormViewModel : ObservableObject, IFormularioDialogo
{
    private readonly int _movimentoId;

    public string Resumo { get; }
    public MeioPagamento[] Meios { get; } = Enum.GetValues<MeioPagamento>();

    [ObservableProperty] private string _pagador = "";
    [ObservableProperty] private MeioPagamento _meio = MeioPagamento.Dinheiro;
    [ObservableProperty] private string _erro = "";

    public ReciboReceitaFormViewModel(int movimentoId)
    {
        _movimentoId = movimentoId;

        using var db = App.AbrirDb();
        var m = db.Movimentos.Find(movimentoId)
                ?? throw new InvalidOperationException("Movimento não encontrado.");

        Resumo = $"{m.Descricao} · {m.Valor:C2} · {m.Data:dd/MM/yyyy}";
        Pagador = m.PagadorRecibo ?? "";
        Meio = m.Meio ?? MeioPagamento.Dinheiro;
    }

    public bool TentarGuardar()
    {
        Erro = "";
        if (string.IsNullOrWhiteSpace(Pagador))
        {
            Erro = "Indica o nome de quem pagou.";
            return false;
        }

        try
        {
            using var db = App.AbrirDb();
            var m = db.Movimentos.First(x => x.Id == _movimentoId);
            m.PagadorRecibo = Pagador.Trim();
            m.Meio = Meio;
            db.SaveChanges();

            Recibos.Abrir(db, _movimentoId);
            return true;
        }
        catch (Exception ex)
        {
            Erro = "Não foi possível gerar o recibo: " + ex.Message;
            return false;
        }
    }
}