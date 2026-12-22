using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gdrc.Data.Migrations;

/// <inheritdoc />
public partial class _20261222223947_AnoArquivo_1 : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Movimentos_Capa_NumeroArquivo",
            table: "Movimentos");

        migrationBuilder.Sql(
            "UPDATE Movimentos SET AnoArquivo = CAST(strftime('%Y', Data) AS INTEGER) WHERE Capa IS NOT NULL;");

        migrationBuilder.CreateIndex(
            name: "IX_Movimentos_Capa_AnoArquivo_NumeroArquivo",
            table: "Movimentos",
            columns: new[] { "Capa", "AnoArquivo", "NumeroArquivo" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Movimentos_Capa_AnoArquivo_NumeroArquivo",
            table: "Movimentos");

        migrationBuilder.CreateIndex(
            name: "IX_Movimentos_Capa_NumeroArquivo",
            table: "Movimentos",
            columns: new[] { "Capa", "NumeroArquivo" },
            unique: true);
    }
}
