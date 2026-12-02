using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartLine.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AcompanhamentoAutomatico : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ConfiguracaoPlc",
                table: "Acompanhamentos",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TipoColeta",
                table: "Acompanhamentos",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<long>(
                name: "UltimoContadorProducaoPlc",
                table: "Acompanhamentos",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "UltimoContadorRefugoPlc",
                table: "Acompanhamentos",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ConfiguracaoPlc",
                table: "Acompanhamentos");

            migrationBuilder.DropColumn(
                name: "TipoColeta",
                table: "Acompanhamentos");

            migrationBuilder.DropColumn(
                name: "UltimoContadorProducaoPlc",
                table: "Acompanhamentos");

            migrationBuilder.DropColumn(
                name: "UltimoContadorRefugoPlc",
                table: "Acompanhamentos");
        }
    }
}
