using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EliminarPresupuesto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "eliminada_en",
                table: "versiones_presupuesto",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "eliminada_por_usuario_id",
                table: "versiones_presupuesto",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "eliminada_en",
                table: "versiones_presupuesto");

            migrationBuilder.DropColumn(
                name: "eliminada_por_usuario_id",
                table: "versiones_presupuesto");
        }
    }
}
