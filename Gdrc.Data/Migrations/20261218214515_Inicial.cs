using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gdrc.Data.Migrations;

/// <inheritdoc />
public partial class _20261218214515_Inicial : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Contas",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Nome = table.Column<string>(type: "TEXT", nullable: false),
                SaldoInicial = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Contas", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Fornecedores",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Nome = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Fornecedores", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "QuotasAnuais",
            columns: table => new
            {
                Ano = table.Column<int>(type: "INTEGER", nullable: false),
                Valor = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QuotasAnuais", x => x.Ano);
            });

        migrationBuilder.CreateTable(
            name: "Socios",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Numero = table.Column<int>(type: "INTEGER", nullable: false),
                Nome = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                Estado = table.Column<string>(type: "TEXT", nullable: false),
                AnoEntrada = table.Column<int>(type: "INTEGER", nullable: false),
                Telemovel = table.Column<string>(type: "TEXT", nullable: true),
                Email = table.Column<string>(type: "TEXT", nullable: true),
                Morada = table.Column<string>(type: "TEXT", nullable: true),
                Observacoes = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Socios", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Movimentos",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                ContaId = table.Column<int>(type: "INTEGER", nullable: false),
                Data = table.Column<DateOnly>(type: "TEXT", nullable: false),
                Tipo = table.Column<string>(type: "TEXT", nullable: false),
                Valor = table.Column<long>(type: "INTEGER", nullable: false),
                Descricao = table.Column<string>(type: "TEXT", nullable: false),
                Meio = table.Column<string>(type: "TEXT", nullable: true),
                Observacoes = table.Column<string>(type: "TEXT", nullable: true),
                SocioId = table.Column<int>(type: "INTEGER", nullable: true),
                FornecedorId = table.Column<int>(type: "INTEGER", nullable: true),
                Capa = table.Column<string>(type: "TEXT", nullable: true),
                NumeroArquivo = table.Column<int>(type: "INTEGER", nullable: true),
                TransferenciaId = table.Column<Guid>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Movimentos", x => x.Id);
                table.ForeignKey(
                    name: "FK_Movimentos_Contas_ContaId",
                    column: x => x.ContaId,
                    principalTable: "Contas",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Movimentos_Fornecedores_FornecedorId",
                    column: x => x.FornecedorId,
                    principalTable: "Fornecedores",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Movimentos_Socios_SocioId",
                    column: x => x.SocioId,
                    principalTable: "Socios",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Contas_Nome",
            table: "Contas",
            column: "Nome",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Fornecedores_Nome",
            table: "Fornecedores",
            column: "Nome",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Movimentos_Capa_NumeroArquivo",
            table: "Movimentos",
            columns: new[] { "Capa", "NumeroArquivo" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Movimentos_ContaId",
            table: "Movimentos",
            column: "ContaId");

        migrationBuilder.CreateIndex(
            name: "IX_Movimentos_Data",
            table: "Movimentos",
            column: "Data");

        migrationBuilder.CreateIndex(
            name: "IX_Movimentos_FornecedorId",
            table: "Movimentos",
            column: "FornecedorId");

        migrationBuilder.CreateIndex(
            name: "IX_Movimentos_SocioId",
            table: "Movimentos",
            column: "SocioId");

        migrationBuilder.CreateIndex(
            name: "IX_Movimentos_TransferenciaId",
            table: "Movimentos",
            column: "TransferenciaId");

        migrationBuilder.CreateIndex(
            name: "IX_Socios_Numero",
            table: "Socios",
            column: "Numero",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Movimentos");

        migrationBuilder.DropTable(
            name: "QuotasAnuais");

        migrationBuilder.DropTable(
            name: "Contas");

        migrationBuilder.DropTable(
            name: "Fornecedores");

        migrationBuilder.DropTable(
            name: "Socios");
    }
}
