using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartLine.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class TabelasPlc : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TabelasPlc",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nome = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    LeituraStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TabelasPlc", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TabelasPlcDados",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    TabelaPlcId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Dado = table.Column<int>(type: "INTEGER", nullable: false),
                    Tipo = table.Column<int>(type: "INTEGER", nullable: false),
                    Endereco = table.Column<int>(type: "INTEGER", nullable: false),
                    Bit = table.Column<int>(type: "INTEGER", nullable: true)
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
                    Ordem = table.Column<int>(type: "INTEGER", nullable: false),
                    Valor = table.Column<long>(type: "INTEGER", nullable: false),
                    Texto = table.Column<string>(type: "TEXT", maxLength: 28, nullable: false),
                    ContaComo = table.Column<int>(type: "INTEGER", nullable: true)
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
                name: "IX_TabelasPlc_Nome",
                table: "TabelasPlc",
                column: "Nome",
                unique: true);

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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TabelasPlcDados");

            migrationBuilder.DropTable(
                name: "TabelasPlcStatus");

            migrationBuilder.DropTable(
                name: "TabelasPlc");
        }
    }
}
