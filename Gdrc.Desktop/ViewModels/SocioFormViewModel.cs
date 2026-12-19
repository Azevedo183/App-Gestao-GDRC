using CommunityToolkit.Mvvm.ComponentModel;
using Gdrc.Core;
using Microsoft.EntityFrameworkCore;

namespace Gdrc.Desktop.ViewModels;

public partial class SocioFormViewModel : ObservableObject, IFormularioDialogo
{
    private readonly int? _id;

    public string Titulo { get; }

    [ObservableProperty] private string _numero = "";
    [ObservableProperty] private string _nome = "";
    [ObservableProperty] private bool _ativo = true;
    [ObservableProperty] private string _anoEntrada = DateTime.Today.Year.ToString();
    [ObservableProperty] private string _telemovel = "";
    [ObservableProperty] private string _email = "";
    [ObservableProperty] private string _morada = "";
    [ObservableProperty] private string _observacoes = "";
    [ObservableProperty] private string _erro = "";
    [ObservableProperty] private bool _cartaoEntregue;

    /// <summary>Novo sócio: sugere o número seguinte.</summary>
    public SocioFormViewModel()
    {
        Titulo = "Novo sócio";
        using var db = App.AbrirDb();
        var maximo = db.Socios.Select(s => (int?)s.Numero).Max() ?? 0;
        Numero = (maximo + 1).ToString();
    }

    /// <summary>Editar um sócio existente.</summary>
    public SocioFormViewModel(int id)
    {
        _id = id;
        Titulo = "Editar sócio";
        using var db = App.AbrirDb();
        var s = db.Socios.AsNoTracking().First(x => x.Id == id);
        Numero = s.Numero.ToString();
        Nome = s.Nome;
        Ativo = s.Estado == EstadoSocio.Ativo;
        AnoEntrada = s.AnoEntrada.ToString();
        Telemovel = s.Telemovel ?? "";
        Email = s.Email ?? "";
        Morada = s.Morada ?? "";
        Observacoes = s.Observacoes ?? "";
        CartaoEntregue = s.Cartao == EstadoCartao.Entregue;
    }

    /// <summary>Valida e grava. Devolve false (e preenche Erro) se algo estiver mal.</summary>
    public bool TentarGuardar()
    {
        Erro = "";

        if (!int.TryParse(Numero, out var numero) || numero <= 0)
        {
            Erro = "O número de sócio tem de ser um número positivo.";
            return false;
        }
        if (string.IsNullOrWhiteSpace(Nome))
        {
            Erro = "O nome é obrigatório.";
            return false;
        }
        if (!int.TryParse(AnoEntrada, out var ano) || ano < 2000 || ano > DateTime.Today.Year + 1)
        {
            Erro = "Ano de entrada inválido.";
            return false;
        }

        using var db = App.AbrirDb();

        var idAtual = _id ?? 0;
        if (db.Socios.Any(s => s.Numero == numero && s.Id != idAtual))
        {
            Erro = $"Já existe o sócio nº {numero}.";
            return false;
        }

        var socio = _id is int id ? db.Socios.First(s => s.Id == id) : new Socio();
        socio.Numero = numero;
        socio.Nome = Nome.Trim();
        socio.Estado = Ativo ? EstadoSocio.Ativo : EstadoSocio.Inativo;
        socio.AnoEntrada = ano;
        socio.Cartao = CartaoEntregue ? EstadoCartao.Entregue : EstadoCartao.Pendente;
        socio.Telemovel = Texto(Telemovel);
        socio.Email = Texto(Email);
        socio.Morada = Texto(Morada);
        socio.Observacoes = Texto(Observacoes);

        if (_id is null) db.Socios.Add(socio);
        db.SaveChanges();
        return true;
    }

    private static string? Texto(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}