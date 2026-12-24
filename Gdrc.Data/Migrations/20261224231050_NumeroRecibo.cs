using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gdrc.Data.Migrations;

/// <inheritdoc />
public partial class _20261224231050_NumeroRecibo : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "AnoRecibo",
            table: "Movimentos",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "NumeroRecibo",
            table: "Movimentos",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PagadorRecibo",
            table: "Movimentos",
            type: "TEXT",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Movimentos_AnoRecibo_NumeroRecibo",
            table: "Movimentos",
            columns: new[] { "AnoRecibo", "NumeroRecibo" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Movimentos_AnoRecibo_NumeroRecibo",
            table: "Movimentos");

        migrationBuilder.DropColumn(
            name: "AnoRecibo",
            table: "Movimentos");

        migrationBuilder.DropColumn(
            name: "NumeroRecibo",
            table: "Movimentos");

        migrationBuilder.DropColumn(
            name: "PagadorRecibo",
            table: "Movimentos");
    }
}
