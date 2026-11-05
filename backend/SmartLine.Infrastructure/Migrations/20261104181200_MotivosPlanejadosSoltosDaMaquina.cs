using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartLine.Infrastructure.Migrations
{
    /// <summary>
    /// Só dados, numa migration separada: no SQLite o EF reconstrói a tabela (coluna anulável) no fim
    /// da migration anterior, e um UPDATE na mesma migration rodaria antes, ainda com NOT NULL.
    /// </summary>
    public partial class MotivosPlanejadosSoltosDaMaquina : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Os motivos planejados existiam por máquina (compartilhados pela linha na tela);
            // agora são uma lista só da instalação: soltam da máquina. Tipo 2 = Planejada.
            migrationBuilder.Sql("UPDATE \"MotivosParada\" SET \"MaquinaId\" = NULL WHERE \"Tipo\" = 2;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Sem máquina dona o planejado não cabe no modelo antigo: sai (as paradas que o usam ficam sem motivo).
            migrationBuilder.Sql("UPDATE \"Paradas\" SET \"MotivoId\" = NULL WHERE \"MotivoId\" IN (SELECT \"Id\" FROM \"MotivosParada\" WHERE \"MaquinaId\" IS NULL);");
            migrationBuilder.Sql("DELETE FROM \"MotivosParada\" WHERE \"MaquinaId\" IS NULL;");
        }
    }
}
