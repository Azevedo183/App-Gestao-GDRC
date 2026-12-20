using System.Globalization;
using System.Text;
using Gdrc.Core;
using Microsoft.EntityFrameworkCore;

namespace Gdrc.Data;

public class RelatorioImportacao
{
    public Dictionary<string, int> Contagens { get; } = new();
    public List<string> Avisos { get; } = new();
    public List<string> Saldos { get; } = new();

    public string ComoTexto()
    {
        var sb = new StringBuilder();
        sb.AppendLine("IMPORTAÇÃO CONCLUÍDA").AppendLine();
        foreach (var (nome, n) in Contagens) sb.AppendLine($"{nome}: {n}");

        sb.AppendLine().AppendLine("Saldos das contas (nova app / Baserow):");
        foreach (var s in Saldos) sb.AppendLine("  " + s);

        if (Avisos.Count > 0)
        {
            sb.AppendLine().AppendLine($"Avisos ({Avisos.Count}):");
            foreach (var a in Avisos) sb.AppendLine("  • " + a);
        }
        return sb.ToString();
    }
}

/// <summary>
/// Importa os CSV exportados do Baserow (separador ';') para uma base de dados VAZIA.
/// Pasta esperada: sócios.csv, quotas.csv, despesas.csv, caixas_do_bar.csv,
/// receitas.csv, transferencias.csv e contas.csv.
/// </summary>
public static class ImportadorBaserow
{
    // Quota sem conta no Baserow (Pedro Manuel Cunha Fernandes): vai para esta conta.
    private const string ContaQuotaSemConta = "Bar Principal";

    // Fornecedores com gralhas no Baserow -> nome certo.
    private static readonly Dictionary<string, string> AliasFornecedor = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Marco Frio"] = "Macro Frio",
        ["JOPMAT"] = "JOPMART",
        ["Feitas"] = "Freitas",
        ["E. Leclerc"] = "E.Leclerc",
        ["Elecler"] = "E.Leclerc",
        ["Padaria Doce Lamego"] = "Doce Lamego",
        ["Financas"] = "Finanças",
    };

    public static bool BaseTemDados(GdrcDbContext db) =>
        db.Socios.Any() || db.Movimentos.Any() || db.Contas.Any()
        || db.Fornecedores.Any() || db.QuotasAnuais.Any();

    public static void ApagarTudo(GdrcDbContext db)
    {
        using var tx = db.Database.BeginTransaction();
        db.Movimentos.ExecuteDelete();     // primeiro os movimentos (referem tudo o resto)
        db.Socios.ExecuteDelete();
        db.Fornecedores.ExecuteDelete();
        db.Contas.ExecuteDelete();
        db.QuotasAnuais.ExecuteDelete();
        tx.Commit();
    }

    public static RelatorioImportacao Importar(GdrcDbContext db, string pasta,
        int anoQuotas = 2026, IReadOnlyDictionary<int, decimal>? quotaPorAno = null)
    {
        if (BaseTemDados(db))
            throw new InvalidOperationException("A base de dados já tem dados: a importação só funciona numa base vazia.");

        // 2026 foi 10 € (é o que o Baserow cobrava); a partir de 2027 são 20 €. Editável nas Configurações.
        quotaPorAno ??= new Dictionary<int, decimal> { [2026] = 10m, [2027] = 20m };
        var valorQuota = quotaPorAno[anoQuotas];
        var rel = new RelatorioImportacao();

        var csvContas = Ler(pasta, "contas.csv", "Nome", "Saldo inicial", "Saldo atual");
        var csvSocios = Ler(pasta, "sócios.csv", "Nº Sócio", "Nome", "Estado");
        var csvQuotas = Ler(pasta, "quotas.csv", "Sócio", "Conta", "Valor", "Data");
        var csvBar = Ler(pasta, "caixas_do_bar.csv", "Data", "Conta", "Dinheiro", "MB WAY", "Outros", "Observações");
        var csvReceitas = Ler(pasta, "receitas.csv", "Descrição", "Data", "Conta", "Valor");
        var csvDespesas = Ler(pasta, "despesas.csv", "Descrição", "Data", "Fornecedor", "Valor",
            "Origem da despesa", "Caixa de Pagamento", "Nº fatura", "Observações");
        var csvTransf = Ler(pasta, "transferencias.csv", "Descrição", "Data", "Origem", "Destino", "Valor");

        using var tx = db.Database.BeginTransaction();

        // ---------- 1) Dados-base: contas, quotas, sócios, fornecedores ----------
        var contas = new Dictionary<string, Conta>(StringComparer.OrdinalIgnoreCase);
        foreach (var l in csvContas)
            contas[l["Nome"]] = new Conta { Nome = l["Nome"], SaldoInicial = Dec(l["Saldo inicial"]) };
        db.Contas.AddRange(contas.Values);

        db.QuotasAnuais.AddRange(quotaPorAno.Select(kv => new QuotaAnual { Ano = kv.Key, Valor = kv.Value }));
        rel.Avisos.Add("Quotas definidas: " +
                       string.Join(", ", quotaPorAno.Select(kv => $"{kv.Key} = {kv.Value:N2} €")) +
                       " (podes alterar nas Configurações).");

        var socios = new Dictionary<string, Socio>(StringComparer.OrdinalIgnoreCase);
        foreach (var l in csvSocios)
        {
            var nome = l["Nome"];
            var numero = l["Nº Sócio"];
            if (Opc(l, "Estado") == "")
                rel.Avisos.Add($"Sócio nº {numero} ({nome}) sem estado: importado como Inativo.");
            if (!nome.Contains(' '))
                rel.Avisos.Add($"Sócio nº {numero}: nome incompleto ('{nome}').");

            var anoTexto = Opc(l, "Ano inicial");
            var socio = new Socio
            {
                Numero = int.Parse(numero, CultureInfo.InvariantCulture),
                Nome = nome,
                Estado = l["Estado"] == "Ativo" ? EstadoSocio.Ativo : EstadoSocio.Inativo,
                AnoEntrada = anoTexto == "" ? anoQuotas : (int)Dec(anoTexto),
                Cartao = Opc(l, "Tem cartão") == "Sim" ? EstadoCartao.Entregue : EstadoCartao.Pendente,
                Telemovel = Txt(Opc(l, "Telemóvel")),
                Email = Txt(Opc(l, "Email")),
                Morada = Txt(Opc(l, "Morada")),
                Observacoes = Txt(Opc(l, "Observações")),
            };
            db.Socios.Add(socio);
            if (!socios.TryAdd(nome, socio))
                rel.Avisos.Add($"Nome repetido: '{nome}'. As quotas ficam ligadas ao primeiro sócio com esse nome.");
        }

        var fornecedores = new Dictionary<string, Fornecedor>(StringComparer.OrdinalIgnoreCase);
        Fornecedor? ObterFornecedor(string bruto)
        {
            var nome = bruto.Trim();
            if (nome == "") return null;
            if (AliasFornecedor.TryGetValue(nome, out var certo)) nome = certo;
            if (!fornecedores.TryGetValue(nome, out var f))
            {
                f = new Fornecedor { Nome = nome };
                fornecedores[nome] = f;
                db.Fornecedores.Add(f);
            }
            return f;
        }
        foreach (var l in csvDespesas) _ = ObterFornecedor(l["Fornecedor"]);

        db.SaveChanges();   // gera os Ids de que os movimentos precisam

        Conta ContaPor(string nome, string onde) =>
            contas.TryGetValue(nome.Trim(), out var c)
                ? c
                : throw new InvalidOperationException($"A conta '{nome}' ({onde}) não existe em contas.csv.");

        // ---------- 2) Movimentos ----------
        var movimentos = new List<Movimento>();
        int nQuotas = 0, nFechos = 0, nReceitas = 0, nDespesas = 0, nTransferencias = 0;

        foreach (var l in csvQuotas)
        {
            if (!socios.TryGetValue(l["Sócio"], out var socio))
                throw new InvalidOperationException($"Há uma quota de um sócio que não existe: '{l["Sócio"]}'.");

            var nomeConta = l["Conta"];
            if (nomeConta == "")
            {
                nomeConta = ContaQuotaSemConta;
                rel.Avisos.Add($"Quota de {socio.Nome} sem conta: atribuída a '{ContaQuotaSemConta}'.");
            }

            var valor = Dec(l["Valor"]);
            var m = new Movimento
            {
                ContaId = ContaPor(nomeConta, "quotas.csv").Id,
                Data = Data(l["Data"]),
                Tipo = TipoMovimento.Quota,
                Valor = valor,
                Descricao = $"Quota {anoQuotas} — {socio.Nome}",
                SocioId = socio.Id,
                AnoQuota = anoQuotas
            };

            if (valor > valorQuota)
            {
                // Pagamento acima da quota do ano = adiantamento: consome as quotas dos anos seguintes.
                var restante = valor;
                var cobertos = new List<int>();
                for (var ano = anoQuotas + 1; quotaPorAno.TryGetValue(ano, out var q) && restante >= q; ano++)
                {
                    cobertos.Add(ano);
                    restante -= q;
                }
                m.AnoQuota = null;
                m.Descricao = $"Quotas adiantadas — {socio.Nome}";
                m.Observacoes = cobertos.Count > 0
                    ? $"Adiantamento de quotas ({string.Join(", ", cobertos)})"
                    : "Adiantamento de quotas";
                rel.Avisos.Add($"{socio.Nome}: pagamento de {valor:N2} € tratado como {m.Observacoes.ToLower()}.");
            }

            movimentos.Add(m);
            nQuotas++;
        }

        foreach (var l in csvBar)
        {
            var conta = ContaPor(l["Conta"], "caixas_do_bar.csv");
            var data = Data(l["Data"]);
            var responsavel = Txt(l["Observações"]);

            // Um movimento por forma de pagamento: o ecrã do bar junta-os outra vez num só fecho.
            foreach (var (meio, coluna) in new[]
                     { (MeioPagamento.Dinheiro, "Dinheiro"), (MeioPagamento.MbWay, "MB WAY"), (MeioPagamento.Outro, "Outros") })
            {
                var valor = Dec(l[coluna]);
                if (valor <= 0) continue;
                movimentos.Add(new Movimento
                {
                    ContaId = conta.Id,
                    Data = data,
                    Tipo = TipoMovimento.Bar,
                    Valor = valor,
                    Descricao = $"Fecho de bar — {data:dd/MM/yyyy}",
                    Meio = meio,
                    Observacoes = responsavel
                });
            }
            nFechos++;
        }

        foreach (var l in csvReceitas)
        {
            var conta = ContaPor(l["Conta"], "receitas.csv");
            var valor = Dec(l["Valor"]);

            if (l["Data"] == "")
            {
                conta.SaldoInicial += valor;   // receita sem data = saldo de abertura
                rel.Avisos.Add($"Receita '{l["Descrição"]}' ({valor:N2} €) sem data: somada ao saldo inicial de '{conta.Nome}'.");
                continue;
            }

            movimentos.Add(new Movimento
            {
                ContaId = conta.Id,
                Data = Data(l["Data"]),
                Tipo = TipoMovimento.Receita,
                Valor = valor,
                Descricao = l["Descrição"]
            });
            nReceitas++;
        }

        foreach (var l in csvDespesas)
        {
            var conta = ContaPor(l["Caixa de Pagamento"], "despesas.csv");
            var forn = ObterFornecedor(l["Fornecedor"]);
            if (forn is null)
                rel.Avisos.Add($"Despesa '{l["Descrição"]}' ({l["Valor"]} €) sem fornecedor.");

            // A capa é onde a fatura está arquivada e pode ser diferente da conta que pagou.
            CapaArquivo capa;
            switch (l["Origem da despesa"])
            {
                case "Grupo":
                    capa = CapaArquivo.Grupo;
                    break;
                case "Bar Principal":
                case "Bar Campo":
                    capa = CapaArquivo.Bar;
                    break;
                default:
                    capa = CapaArquivo.Grupo;
                    rel.Avisos.Add($"Despesa '{l["Descrição"]}' sem origem: assumida a capa Grupo, nº {l["Nº fatura"]} (confirmar).");
                    break;
            }

            movimentos.Add(new Movimento
            {
                ContaId = conta.Id,
                Data = Data(l["Data"]),
                Tipo = TipoMovimento.Despesa,
                Valor = -Dec(l["Valor"]),    // saída: negativo
                Descricao = l["Descrição"],
                FornecedorId = forn?.Id,
                Capa = capa,
                NumeroArquivo = l["Nº fatura"] == "" ? null : int.Parse(l["Nº fatura"], CultureInfo.InvariantCulture),
                Observacoes = Txt(l["Observações"])
            });
            nDespesas++;
        }

        foreach (var l in csvTransf)
        {
            var origem = ContaPor(l["Origem"], "transferencias.csv");
            var destino = ContaPor(l["Destino"], "transferencias.csv");
            var data = Data(l["Data"]);
            var valor = Dec(l["Valor"]);
            var par = Guid.NewGuid();

            movimentos.Add(new Movimento
            {
                ContaId = origem.Id,
                Data = data,
                Tipo = TipoMovimento.Transferencia,
                Valor = -valor,
                Descricao = l["Descrição"],
                TransferenciaId = par
            });
            movimentos.Add(new Movimento
            {
                ContaId = destino.Id,
                Data = data,
                Tipo = TipoMovimento.Transferencia,
                Valor = valor,
                Descricao = l["Descrição"],
                TransferenciaId = par
            });
            nTransferencias++;
        }

        db.Movimentos.AddRange(movimentos);
        db.SaveChanges();
        tx.Commit();

        // ---------- 3) Relatório e conferência dos saldos ----------
        rel.Contagens["Contas"] = contas.Count;
        rel.Contagens["Sócios"] = socios.Count;
        rel.Contagens["Fornecedores"] = fornecedores.Count;
        rel.Contagens["Pagamentos de quotas"] = nQuotas;
        rel.Contagens["Fechos de bar"] = nFechos;
        rel.Contagens["Receitas"] = nReceitas;
        rel.Contagens["Despesas"] = nDespesas;
        rel.Contagens["Transferências"] = nTransferencias;

        var todos = db.Movimentos.AsNoTracking().ToList();
        foreach (var l in csvContas)
        {
            var c = contas[l["Nome"]];
            var calculado = c.SaldoInicial + todos.Where(m => m.ContaId == c.Id).Sum(m => m.Valor);
            var esperado = Dec(l["Saldo atual"]);
            var dif = calculado - esperado;
            rel.Saldos.Add($"{c.Nome}: {calculado:N2} € (Baserow: {esperado:N2} €)" +
                           (dif == 0 ? " ✓" : $" — diferença {dif:+0.00;-0.00} €"));
        }
        return rel;
    }

    // ---------- utilitários ----------

    private static string Opc(Dictionary<string, string> linha, string coluna) =>
        linha.TryGetValue(coluna, out var v) ? v : "";

    private static decimal Dec(string s) =>
        string.IsNullOrWhiteSpace(s) ? 0m : decimal.Parse(s, CultureInfo.InvariantCulture);

    private static DateOnly Data(string s) =>
        DateOnly.TryParseExact(s, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d
            : throw new FormatException($"Data inválida: '{s}' (esperado dd/MM/aaaa).");

    private static string? Txt(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    /// <summary>Leitor CSV mínimo: separador ';', aspas opcionais, 1.ª linha = cabeçalho.</summary>
    private static List<Dictionary<string, string>> Ler(string pasta, string ficheiro, params string[] obrigatorias)
    {
        var caminho = Path.Combine(pasta, ficheiro);
        if (!File.Exists(caminho) && ficheiro == "sócios.csv")
            caminho = Path.Combine(pasta, "socios.csv");
        if (!File.Exists(caminho))
            throw new FileNotFoundException($"Falta o ficheiro {ficheiro} na pasta escolhida.");

        var texto = File.ReadAllText(caminho, Encoding.UTF8);   // remove o BOM
        var linhas = new List<List<string>>();
        var linha = new List<string>();
        var campo = new StringBuilder();
        var aspas = false;

        for (var i = 0; i < texto.Length; i++)
        {
            var c = texto[i];
            if (aspas)
            {
                if (c == '"')
                {
                    if (i + 1 < texto.Length && texto[i + 1] == '"') { campo.Append('"'); i++; }
                    else aspas = false;
                }
                else campo.Append(c);
            }
            else if (c == '"') aspas = true;
            else if (c == ';') { linha.Add(campo.ToString()); campo.Clear(); }
            else if (c == '\r') { }
            else if (c == '\n') { linha.Add(campo.ToString()); campo.Clear(); linhas.Add(linha); linha = new(); }
            else campo.Append(c);
        }
        if (campo.Length > 0 || linha.Count > 0) { linha.Add(campo.ToString()); linhas.Add(linha); }

        if (linhas.Count == 0)
            throw new InvalidOperationException($"O ficheiro {ficheiro} está vazio.");

        var cabecalho = linhas[0].Select(h => h.Trim()).ToList();
        foreach (var o in obrigatorias)
            if (!cabecalho.Contains(o))
                throw new InvalidOperationException($"O ficheiro {ficheiro} não tem a coluna '{o}'.");

        var resultado = new List<Dictionary<string, string>>();
        foreach (var l in linhas.Skip(1))
        {
            if (l.All(x => x.Length == 0)) continue;
            var d = new Dictionary<string, string>();
            for (var k = 0; k < cabecalho.Count; k++)
                d[cabecalho[k]] = k < l.Count ? l[k].Trim() : "";
            resultado.Add(d);
        }
        return resultado;
    }
}