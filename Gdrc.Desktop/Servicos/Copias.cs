using System.IO;
using System.Text.Json;
using Gdrc.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Gdrc.Desktop.Servicos;

public record DefinicoesApp(string? PastaCopias = null, int Manter = 30);

public static class Copias
{
    private static string FicheiroDefinicoes => Path.Combine(App.PastaDados, "definicoes.json");

    public static string PastaPadrao => Path.Combine(App.PastaDados, "Copias");

    public static DefinicoesApp Ler()
    {
        try
        {
            if (File.Exists(FicheiroDefinicoes))
                return JsonSerializer.Deserialize<DefinicoesApp>(File.ReadAllText(FicheiroDefinicoes))
                       ?? new DefinicoesApp();
        }
        catch
        {
            // ficheiro estragado: usa os valores por omissão
        }
        return new DefinicoesApp();
    }

    public static void Guardar(DefinicoesApp definicoes)
    {
        Directory.CreateDirectory(App.PastaDados);
        File.WriteAllText(FicheiroDefinicoes,
            JsonSerializer.Serialize(definicoes, new JsonSerializerOptions { WriteIndented = true }));
    }

    public static string PastaCopias
    {
        get
        {
            var escolhida = Ler().PastaCopias;
            return string.IsNullOrWhiteSpace(escolhida) ? PastaPadrao : escolhida;
        }
    }

    /// <summary>Cria uma cópia consistente da base de dados e devolve o caminho do ficheiro.</summary>
    public static string FazerCopia(string etiqueta = "")
    {
        var pasta = PastaCopias;
        Directory.CreateDirectory(pasta);

        var sufixo = etiqueta == "" ? "" : "-" + etiqueta;
        var destino = Path.Combine(pasta, $"gdrc-{DateTime.Now:yyyy-MM-dd-HHmmss}{sufixo}.db");

        // VACUUM INTO copia a base de dados inteira de forma segura, mesmo com a app aberta.
        using (var db = App.AbrirDb())
            db.Database.ExecuteSqlRaw($"VACUUM INTO '{destino.Replace("'", "''")}'");

        Limpar(pasta);
        return destino;
    }

    public static bool TemCopiaDeHoje()
    {
        var pasta = PastaCopias;
        return Directory.Exists(pasta) &&
               Directory.GetFiles(pasta, $"gdrc-{DateTime.Now:yyyy-MM-dd}-*.db").Length > 0;
    }

    public static DateTime? UltimaCopia()
    {
        var pasta = PastaCopias;
        if (!Directory.Exists(pasta)) return null;

        var ultima = new DirectoryInfo(pasta).GetFiles("gdrc-*.db")
            .OrderByDescending(f => f.Name)   // o nome começa pela data e hora
            .FirstOrDefault();
        return ultima?.LastWriteTime;
    }

    private static void Limpar(string pasta)
    {
        var manter = Math.Max(5, Ler().Manter);
        var antigas = new DirectoryInfo(pasta).GetFiles("gdrc-*.db")
            .OrderByDescending(f => f.Name)
            .Skip(manter);

        foreach (var f in antigas)
        {
            try { f.Delete(); } catch { /* se não der agora, tenta-se da próxima vez */ }
        }
    }

    /// <summary>Substitui a base de dados atual pela cópia escolhida (guarda antes uma cópia do que existe).</summary>
    public static void Restaurar(string ficheiro)
    {
        // 1) Confirma que o ficheiro é mesmo uma base de dados desta aplicação
        try
        {
            var opcoes = new DbContextOptionsBuilder<GdrcDbContext>()
                .UseSqlite($"Data Source={ficheiro};Mode=ReadOnly")
                .Options;
            using var teste = new GdrcDbContext(opcoes);
            _ = teste.Socios.Count();
            _ = teste.Movimentos.Count();
        }
        catch (Exception)
        {
            throw new InvalidOperationException("O ficheiro escolhido não parece ser uma cópia desta aplicação.");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
        }

        // 2) Cópia de segurança do que existe agora
        FazerCopia("antes-de-restaurar");

        // 3) Substitui o ficheiro. Fecha primeiro as ligações guardadas em memória.
        SqliteConnection.ClearAllPools();
        File.Copy(ficheiro, App.CaminhoDb, overwrite: true);
        foreach (var extra in new[] { App.CaminhoDb + "-wal", App.CaminhoDb + "-shm" })
            if (File.Exists(extra)) File.Delete(extra);

        // 4) Se a cópia for de uma versão mais antiga da app, atualiza-a
        using var db = App.AbrirDb();
        db.Database.Migrate();
    }
    public static byte[] Instantaneo()
    {
        var temp = Path.Combine(Path.GetTempPath(), $"gdrc-{Guid.NewGuid():N}.db");
        using (var db = App.AbrirDb())
            db.Database.ExecuteSqlRaw($"VACUUM INTO '{temp.Replace("'", "''")}'");
        var dados = File.ReadAllBytes(temp);
        File.Delete(temp);
        return dados;
    }
}