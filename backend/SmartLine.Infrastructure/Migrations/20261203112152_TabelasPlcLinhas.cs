using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartLine.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class TabelasPlcLinhas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TabelasPlcDados");

            migrationBuilder.DropTable(
                name: "TabelasPlcStatus");

            // Acrescentado à mão. As tabelas gravadas até aqui são do modelo anterior (duas listas:
            // dados e status) e não têm como virar linhas: saem todas. A "Sanmartin – Weihenstephan"
            // é recriada no modelo novo quando o backend sobe (GarantirPadraoAsync). Nenhuma medição
            // depende do cadastro — cada uma guarda a própria cópia.
            // Sem isto, a coluna renomeada abaixo levaria o antigo LeituraStatus (0 ou 1) como número do DB.
            migrationBuilder.Sql("DELETE FROM TabelasPlc;");

            migrationBuilder.RenameColumn(
                name: "LeituraStatus",
                table: "TabelasPlc",
                newName: "NumeroDb");

            migrationBuilder.CreateTable(
                name: "TabelasPlcLinhas",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    TabelaPlcId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Ordem = table.Column<int>(type: "INTEGER", nullable: false),
                    Texto = table.Column<string>(type: "TEXT", maxLength: 28, nullable: false),
                    Obrigatorio = table.Column<bool>(type: "INTEGER", nullable: false),
                    Tipo = table.Column<int>(type: "INTEGER", nullable: false),
                    Endereco = table.Column<int>(type: "INTEGER", nullable: false),
                    Bit = table.Column<int>(type: "INTEGER", nullable: true),
                    Uso = table.Column<int>(type: "INTEGER", nullable: true),
                    Valor = table.Column<long>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TabelasPlcLinhas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TabelasPlcLinhas_TabelasPlc_TabelaPlcId",
                        column: x => x.TabelaPlcId,
                        principalTable: "TabelasPlc",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TabelasPlcLinhas_TabelaPlcId_Ordem",
                table: "TabelasPlcLinhas",
                columns: new[] { "TabelaPlcId", "Ordem" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TabelasPlcLinhas");

            // Acrescentado à mão: pelo mesmo motivo do Up, as tabelas do modelo novo não voltam para o antigo.
            migrationBuilder.Sql("DELETE FROM TabelasPlc;");

            migrationBuilder.RenameColumn(
                name: "NumeroDb",
                table: "TabelasPlc",
                newName: "LeituraStatus");

            migrationBuilder.CreateTable(
                name: "TabelasPlcDados",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    TabelaPlcId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Bit = table.Column<int>(type: "INTEGER", nullable: true),
                    Dado = table.Column<int>(type: "INTEGER", nullable: false),
                    Endereco = table.Column<int>(type: "INTEGER", nullable: false),
                    Tipo = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TabelasPlcDados", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TabelasPlcDados_TabelasPlc_TabelaPlcId",
                        column: x => x.TabelaPlcId,
                        principalTable: "TabelasPlc",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TabelasPlcStatus",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    TabelaPlcId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ContaComo = table.Column<int>(type: "INTEGER", nullable: true),
                    Ordem = table.Column<int>(type: "INTEGER", nullable: false),
                    Texto = table.Column<string>(type: "TEXT", maxLength: 28, nullable: false),
                    Valor = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TabelasPlcStatus", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TabelasPlcStatus_TabelasPlc_TabelaPlcId",
                        column: x => x.TabelaPlcId,
                        principalTable: "TabelasPlc",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TabelasPlcDados_TabelaPlcId_Dado",
                table: "TabelasPlcDados",
                columns: new[] { "TabelaPlcId", "Dado" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TabelasPlcStatus_TabelaPlcId_Valor",
                table: "TabelasPlcStatus",
                columns: new[] { "TabelaPlcId", "Valor" },
                unique: true);
        }
    }
}
