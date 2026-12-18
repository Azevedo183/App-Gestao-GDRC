using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Gdrc.Data;

/// <summary>Só é usada pelas ferramentas ('dotnet ef ...'), não pela app.</summary>
public class GdrcDbContextFactory : IDesignTimeDbContextFactory<GdrcDbContext>
{
    public GdrcDbContext CreateDbContext(string[] args)
    {
        var caminho = Path.Combine(Path.GetTempPath(), "gdrc-design.db");
        var opcoes = new DbContextOptionsBuilder<GdrcDbContext>()
            .UseSqlite($"Data Source={caminho}")
            .Options;
        return new GdrcDbContext(opcoes);
    }
}