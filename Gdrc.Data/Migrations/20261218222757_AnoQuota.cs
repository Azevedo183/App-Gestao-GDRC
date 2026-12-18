using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gdrc.Data.Migrations;

/// <inheritdoc />
public partial class _20261218222757_AnoQuota : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "AnoQuota",
            table: "Movimentos",
            type: "INTEGER",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "AnoQuota",
            table: "Movimentos");
    }
}
