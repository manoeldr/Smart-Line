using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartLine.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class VariosWisePorMaquina : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AcompanhamentoCanais_AcompanhamentoId_Canal",
                table: "AcompanhamentoCanais");

            migrationBuilder.AddColumn<int>(
                name: "NumeroWise",
                table: "RegrasClassificacao",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "QuantidadeWise",
                table: "Maquinas",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "NumeroWise",
                table: "AcompanhamentoCanais",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "AcompanhamentoWises",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    AcompanhamentoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Numero = table.Column<int>(type: "INTEGER", nullable: false),
                    EnderecoIp = table.Column<string>(type: "TEXT", maxLength: 45, nullable: false),
                    EmUso = table.Column<bool>(type: "INTEGER", nullable: false),
                    UltimaMensagemEm = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AcompanhamentoWises", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AcompanhamentoWises_Acompanhamentos_AcompanhamentoId",
                        column: x => x.AcompanhamentoId,
                        principalTable: "Acompanhamentos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AcompanhamentoCanais_AcompanhamentoId_NumeroWise_Canal",
                table: "AcompanhamentoCanais",
                columns: new[] { "AcompanhamentoId", "NumeroWise", "Canal" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AcompanhamentoWises_AcompanhamentoId_Numero",
                table: "AcompanhamentoWises",
                columns: new[] { "AcompanhamentoId", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AcompanhamentoWises_EnderecoIp_EmUso",
                table: "AcompanhamentoWises",
                column: "EnderecoIp",
                unique: true,
                filter: "\"EmUso\" = 1");

            // Medicoes IoT antigas (uma por WISE) ganham o registro do WISE 1 com o IP que ja usavam;
            // as que estiverem em andamento continuam sendo encontradas pelo coletor sem reiniciar nada.
            migrationBuilder.Sql("""
                INSERT INTO "AcompanhamentoWises" ("Id", "AcompanhamentoId", "Numero", "EnderecoIp", "EmUso", "UltimaMensagemEm")
                SELECT lower(hex(randomblob(4))) || '-' || lower(hex(randomblob(2))) || '-4' || substr(lower(hex(randomblob(2))), 2) || '-'
                       || substr('89ab', abs(random()) % 4 + 1, 1) || substr(lower(hex(randomblob(2))), 2) || '-' || lower(hex(randomblob(6))),
                       "Id", 1, "EnderecoIpWise", CASE WHEN "FinalizadoEm" IS NULL THEN 1 ELSE 0 END, "UltimaMensagemWiseEm"
                FROM "Acompanhamentos"
                WHERE "EnderecoIpWise" IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AcompanhamentoWises");

            migrationBuilder.DropIndex(
                name: "IX_AcompanhamentoCanais_AcompanhamentoId_NumeroWise_Canal",
                table: "AcompanhamentoCanais");

            migrationBuilder.DropColumn(
                name: "NumeroWise",
                table: "RegrasClassificacao");

            migrationBuilder.DropColumn(
                name: "QuantidadeWise",
                table: "Maquinas");

            migrationBuilder.DropColumn(
                name: "NumeroWise",
                table: "AcompanhamentoCanais");

            migrationBuilder.CreateIndex(
                name: "IX_AcompanhamentoCanais_AcompanhamentoId_Canal",
                table: "AcompanhamentoCanais",
                columns: new[] { "AcompanhamentoId", "Canal" },
                unique: true);
        }
    }
}
