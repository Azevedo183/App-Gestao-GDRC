using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gdrc.Core;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.Globalization;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Gdrc.Desktop.ViewModels;

public record QuotaLinha(int Ano, decimal Valor);

public partial class DefinicoesViewModel : ObservableObject
{
    [ObservableProperty] private string _novoAno = DateTime.Today.Year.ToString();
    [ObservableProperty] private string _novoValor = "";
    [ObservableProperty] private string _erro = "";

    public ObservableCollection<QuotaLinha> Quotas { get; } = new();

    public DefinicoesViewModel() => Carregar();

    private void Carregar()
    {
        Quotas.Clear();
        using var db = App.AbrirDb();
        foreach (var q in db.QuotasAnuais.AsNoTracking().ToList().OrderByDescending(q => q.Ano))
            Quotas.Add(new QuotaLinha(q.Ano, q.Valor));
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
            Erro = "Valor inválido (por exemplo 20 ou 12,50).";
            return;
        }

        using var db = App.AbrirDb();
        var quota = db.QuotasAnuais.Find(ano);
        if (quota is null) db.QuotasAnuais.Add(new QuotaAnual { Ano = ano, Valor = valor });
        else quota.Valor = valor;
        db.SaveChanges();

        NovoValor = "";
        Carregar();
    }
}