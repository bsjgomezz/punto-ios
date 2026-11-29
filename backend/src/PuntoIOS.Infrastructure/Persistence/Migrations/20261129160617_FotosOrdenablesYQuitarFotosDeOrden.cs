using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FotosOrdenablesYQuitarFotosDeOrden : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "eliminada_en",
                table: "fotos_orden",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "eliminada_por_usuario_id",
                table: "fotos_orden",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "orden",
                table: "fotos_celular",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "eliminada_en",
                table: "fotos_orden");

            migrationBuilder.DropColumn(
                name: "eliminada_por_usuario_id",
                table: "fotos_orden");

            migrationBuilder.DropColumn(
                name: "orden",
                table: "fotos_celular");
        }
    }
}
