using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartLine.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class VisaoPorLinhaEZeramento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // A coluna MaquinaLinhaId é renomeada para LinhaId logo abaixo (a câmera deixou de ser de
            // uma máquina e passou a ficar num trecho da linha). O que estava gravado nela era o id de
            // uma máquina da linha, que não serve como id de linha: esvazia antes de renomear. A
            // tabela é de 27/11 e não foi publicada; a câmera é recolocada na linha pelo cadastro.
            migrationBuilder.Sql("UPDATE \"EquipamentosVisao\" SET \"MaquinaLinhaId\" = NULL;");

            migrationBuilder.DropForeignKey(
                name: "FK_EquipamentosVisao_MaquinasLinha_MaquinaLinhaId",
                table: "EquipamentosVisao");

            migrationBuilder.RenameColumn(
                name: "MaquinaLinhaId",
                table: "EquipamentosVisao",
                newName: "LinhaId");

            migrationBuilder.RenameIndex(
                name: "IX_EquipamentosVisao_MaquinaLinhaId",
                table: "EquipamentosVisao",
                newName: "IX_EquipamentosVisao_LinhaId");

            migrationBuilder.AddColumn<Guid>(
                name: "DepoisDaMaquinaLinhaId",
                table: "EquipamentosVisao",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ZeramentosVisao",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    EquipamentoVisaoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Em = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ZeramentosVisao", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ZeramentosVisao_EquipamentosVisao_EquipamentoVisaoId",
                        column: x => x.EquipamentoVisaoId,
                        principalTable: "EquipamentosVisao",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ZeramentosVisao_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EquipamentosVisao_DepoisDaMaquinaLinhaId",
                table: "EquipamentosVisao",
                column: "DepoisDaMaquinaLinhaId");

            migrationBuilder.CreateIndex(
                name: "IX_ZeramentosVisao_EquipamentoVisaoId_Em",
                table: "ZeramentosVisao",
                columns: new[] { "EquipamentoVisaoId", "Em" });

            migrationBuilder.CreateIndex(
                name: "IX_ZeramentosVisao_UsuarioId",
                table: "ZeramentosVisao",
                column: "UsuarioId");

            migrationBuilder.AddForeignKey(
                name: "FK_EquipamentosVisao_Linhas_LinhaId",
                table: "EquipamentosVisao",
                column: "LinhaId",
                principalTable: "Linhas",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_EquipamentosVisao_MaquinasLinha_DepoisDaMaquinaLinhaId",
                table: "EquipamentosVisao",
                column: "DepoisDaMaquinaLinhaId",
                principalTable: "MaquinasLinha",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_EquipamentosVisao_Linhas_LinhaId",
                table: "EquipamentosVisao");

            migrationBuilder.DropForeignKey(
                name: "FK_EquipamentosVisao_MaquinasLinha_DepoisDaMaquinaLinhaId",
                table: "EquipamentosVisao");

            migrationBuilder.DropTable(
                name: "ZeramentosVisao");

            migrationBuilder.DropIndex(
                name: "IX_EquipamentosVisao_DepoisDaMaquinaLinhaId",
                table: "EquipamentosVisao");

            migrationBuilder.DropColumn(
                name: "DepoisDaMaquinaLinhaId",
                table: "EquipamentosVisao");

            migrationBuilder.RenameColumn(
                name: "LinhaId",
                table: "EquipamentosVisao",
                newName: "MaquinaLinhaId");

            migrationBuilder.RenameIndex(
                name: "IX_EquipamentosVisao_LinhaId",
                table: "EquipamentosVisao",
                newName: "IX_EquipamentosVisao_MaquinaLinhaId");

            migrationBuilder.AddForeignKey(
                name: "FK_EquipamentosVisao_MaquinasLinha_MaquinaLinhaId",
                table: "EquipamentosVisao",
                column: "MaquinaLinhaId",
                principalTable: "MaquinasLinha",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }
    }
}
