using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gdrc.Data.Migrations;

/// <inheritdoc />
public partial class _20261228120320_DataInscricao : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateOnly>(
            name: "DataInscricao",
            table: "Socios",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "MesEntrada",
            table: "Socios",
            type: "INTEGER",
            nullable: false,
            defaultValue: 1);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DataInscricao",
            table: "Socios");

        migrationBuilder.DropColumn(
            name: "MesEntrada",
            table: "Socios");
    }
}
