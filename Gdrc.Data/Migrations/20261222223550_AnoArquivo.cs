using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gdrc.Data.Migrations;

/// <inheritdoc />
public partial class _20261222223550_AnoArquivo : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "AnoArquivo",
            table: "Movimentos",
            type: "INTEGER",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "AnoArquivo",
            table: "Movimentos");
    }
}
