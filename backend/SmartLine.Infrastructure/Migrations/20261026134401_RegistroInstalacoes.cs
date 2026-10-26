using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartLine.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RegistroInstalacoes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InstalacoesRegistradas",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Identificacao = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    MacAddress = table.Column<string>(type: "TEXT", maxLength: 12, nullable: false),
                    Observacoes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CriadoEm = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InstalacoesRegistradas", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InstalacoesRegistradas_MacAddress",
                table: "InstalacoesRegistradas",
                column: "MacAddress",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InstalacoesRegistradas");
        }
    }
}
