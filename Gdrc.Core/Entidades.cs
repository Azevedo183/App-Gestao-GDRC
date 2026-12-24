using System;
using System.Collections.Generic;
using System.Text;

namespace Gdrc.Core;

public class Socio
{
    public int Id { get; set; }
    public int Numero { get; set; }
    public string Nome { get; set; } = "";
    public EstadoSocio Estado { get; set; } = EstadoSocio.Inativo;
    public int AnoEntrada { get; set; }
    public EstadoCartao Cartao { get; set; } = EstadoCartao.Pendente;
    public string? Telemovel { get; set; }
    public string? Email { get; set; }
    public string? Morada { get; set; }
    public string? Observacoes { get; set; }

    public List<Movimento> Pagamentos { get; set; } = new();
}

/// <summary>Valor da quota por ano (é o que vais editar em Definições).</summary>
public class QuotaAnual
{
    public int Ano { get; set; }
    public decimal Valor { get; set; }
}

public class Conta
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
    public decimal SaldoInicial { get; set; }
    public List<Movimento> Movimentos { get; set; } = new();
}

public class Fornecedor
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
}

/// <summary>
/// Livro de caixa único. Valor positivo = entrada, negativo = saída.
/// Saldo de uma conta = SaldoInicial + soma dos movimentos.
/// </summary>
public class Movimento
{
    public int Id { get; set; }

    public int ContaId { get; set; }
    public Conta Conta { get; set; } = null!;

    public DateOnly Data { get; set; }
    public TipoMovimento Tipo { get; set; }
    public decimal Valor { get; set; }
    public string Descricao { get; set; } = "";
    public MeioPagamento? Meio { get; set; }
    public string? Observacoes { get; set; }
    public int? AnoArquivo { get; set; }     // ano da fatura: a numeração de cada capa recomeça todos os anos

    // Quotas
    public int? SocioId { get; set; }
    public Socio? Socio { get; set; }
    public int? AnoQuota { get; set; }   // ano a que a quota se refere (vazio nos adiantamentos)

    // Despesas
    public int? FornecedorId { get; set; }
    public Fornecedor? Fornecedor { get; set; }
    public CapaArquivo? Capa { get; set; }
    public int? NumeroArquivo { get; set; }

    // Transferências: as duas pernas partilham o mesmo Guid
    public Guid? TransferenciaId { get; set; }

    // Recibos: numeração própria, sequencial por ano (atribuída na primeira emissão)
    public int? AnoRecibo { get; set; }
    public int? NumeroRecibo { get; set; }
    public string? PagadorRecibo { get; set; }   // receitas: nome de quem pagou (nas quotas é o sócio)
}
