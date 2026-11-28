using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartLine.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class IntegracaoVisao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChavesApi",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nome = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Hash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Final = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                    CriadaEm = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RevogadaEm = table.Column<DateTime>(type: "TEXT", nullable: true),
                    UltimoUsoEm = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChavesApi", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EquipamentosVisao",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Codigo = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Nome = table.Column<string>(type: "TEXT", maxLength: 60, nullable: true),
                    MaquinaLinhaId = table.Column<Guid>(type: "TEXT", nullable: true),
                    EnderecoSistema = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    ChaveSistema = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    CriadoEm = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipamentosVisao", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EquipamentosVisao_MaquinasLinha_MaquinaLinhaId",
                        column: x => x.MaquinaLinhaId,
                        principalTable: "MaquinasLinha",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "LeiturasVisao",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    EquipamentoVisaoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Horario = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RecebidaEm = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Contadores = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeiturasVisao", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LeiturasVisao_EquipamentosVisao_EquipamentoVisaoId",
                        column: x => x.EquipamentoVisaoId,
                        principalTable: "EquipamentosVisao",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChavesApi_Hash",
                table: "ChavesApi",
                column: "Hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EquipamentosVisao_Codigo",
                table: "EquipamentosVisao",
                column: "Codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EquipamentosVisao_MaquinaLinhaId",
                table: "EquipamentosVisao",
                column: "MaquinaLinhaId");

            migrationBuilder.CreateIndex(
                name: "IX_LeiturasVisao_EquipamentoVisaoId_Horario",
                table: "LeiturasVisao",
                columns: new[] { "EquipamentoVisaoId", "Horario" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChavesApi");

            migrationBuilder.DropTable(
                name: "LeiturasVisao");

            migrationBuilder.DropTable(
                name: "EquipamentosVisao");
        }
    }
}
