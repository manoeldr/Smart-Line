using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartLine.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MotivosPlanejadosGlobais : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "MaquinaId",
                table: "MotivosParada",
                type: "TEXT",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "TEXT");

            migrationBuilder.CreateIndex(
                name: "IX_MotivosParada_Tipo_Ativo",
                table: "MotivosParada",
                columns: new[] { "Tipo", "Ativo" });

            // Os motivos planejados existiam por máquina (compartilhados pela linha na tela);
            // agora são uma lista só da instalação: soltam da máquina. Tipo 2 = Planejada.
            migrationBuilder.Sql("""
                UPDATE "MotivosParada" SET "MaquinaId" = NULL WHERE "Tipo" = 2;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Sem máquina dona o planejado não cabe no modelo antigo: sai (as paradas que o usam ficam sem motivo).
            migrationBuilder.Sql("""
                UPDATE "Paradas" SET "MotivoId" = NULL WHERE "MotivoId" IN (SELECT "Id" FROM "MotivosParada" WHERE "MaquinaId" IS NULL);
                DELETE FROM "MotivosParada" WHERE "MaquinaId" IS NULL;
                """);

            migrationBuilder.DropIndex(
                name: "IX_MotivosParada_Tipo_Ativo",
                table: "MotivosParada");

            migrationBuilder.AlterColumn<Guid>(
                name: "MaquinaId",
                table: "MotivosParada",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "TEXT",
                oldNullable: true);
        }
    }
}
