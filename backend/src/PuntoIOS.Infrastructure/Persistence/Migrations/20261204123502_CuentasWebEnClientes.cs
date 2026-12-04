using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CuentasWebEnClientes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "anulada_en",
                table: "clientes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "anulada_por_usuario_id",
                table: "clientes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "reemplazada_por_cliente_id",
                table: "clientes",
                type: "uuid",
                nullable: true);

            migrationBuilder.InsertData(
                table: "permisos",
                columns: new[] { "codigo", "descripcion" },
                values: new object[] { "clientes.anular", "Anular una ficha duplicada y pasar sus equipos y reparaciones a otra" });

            migrationBuilder.InsertData(
                table: "roles_permisos",
                columns: new[] { "permiso_codigo", "rol_id" },
                values: new object[,]
                {
                    { "clientes.anular", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "clientes.anular", new Guid("0195a000-0000-7000-8000-000000000002") },
                    { "clientes.anular", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "clientes.anular", new Guid("0195a000-0000-7000-8000-000000000005") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_clientes_reemplazada_por_cliente_id",
                table: "clientes",
                column: "reemplazada_por_cliente_id");

            migrationBuilder.AddForeignKey(
                name: "FK_clientes_clientes_reemplazada_por_cliente_id",
                table: "clientes",
                column: "reemplazada_por_cliente_id",
                principalTable: "clientes",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_clientes_clientes_reemplazada_por_cliente_id",
                table: "clientes");

            migrationBuilder.DropIndex(
                name: "IX_clientes_reemplazada_por_cliente_id",
                table: "clientes");

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "clientes.anular", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "clientes.anular", new Guid("0195a000-0000-7000-8000-000000000002") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "clientes.anular", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "clientes.anular", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "clientes.anular");

            migrationBuilder.DropColumn(
                name: "anulada_en",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "anulada_por_usuario_id",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "reemplazada_por_cliente_id",
                table: "clientes");
        }
    }
}
