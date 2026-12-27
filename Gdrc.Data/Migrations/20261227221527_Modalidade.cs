using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gdrc.Data.Migrations;

/// <inheritdoc />
public partial class _20261227221527_Modalidade : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "MesInicio",
            table: "QuotasAnuais",
            type: "INTEGER",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<long>(
            name: "ValorMensal",
            table: "QuotasAnuais",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.CreateTable(
            name: "ModalidadesSocio",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                SocioId = table.Column<int>(type: "INTEGER", nullable: false),
                AnoInicio = table.Column<int>(type: "INTEGER", nullable: false),
                Modalidade = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ModalidadesSocio", x => x.Id);
                table.ForeignKey(
                    name: "FK_ModalidadesSocio_Socios_SocioId",
                    column: x => x.SocioId,
                    principalTable: "Socios",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ModalidadesSocio_SocioId_AnoInicio",
            table: "ModalidadesSocio",
            columns: new[] { "SocioId", "AnoInicio" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ModalidadesSocio");

        migrationBuilder.DropColumn(
            name: "MesInicio",
            table: "QuotasAnuais");

        migrationBuilder.DropColumn(
            name: "ValorMensal",
            table: "QuotasAnuais");
    }
}
