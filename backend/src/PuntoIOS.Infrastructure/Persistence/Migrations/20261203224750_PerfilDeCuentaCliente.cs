using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PerfilDeCuentaCliente : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "apellido",
                table: "cuentas_cliente",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "cliente_id",
                table: "cuentas_cliente",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "foto_actualizada_en",
                table: "cuentas_cliente",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "foto_clave",
                table: "cuentas_cliente",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "localidad",
                table: "cuentas_cliente",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "perfil_editado_en",
                table: "cuentas_cliente",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "provincia",
                table: "cuentas_cliente",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "telefono",
                table: "cuentas_cliente",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "vinculada_en",
                table: "cuentas_cliente",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_cuentas_cliente_cliente_id",
                table: "cuentas_cliente",
                column: "cliente_id",
                unique: true,
                filter: "cliente_id IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_cuentas_cliente_clientes_cliente_id",
                table: "cuentas_cliente",
                column: "cliente_id",
                principalTable: "clientes",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_cuentas_cliente_clientes_cliente_id",
                table: "cuentas_cliente");

            migrationBuilder.DropIndex(
                name: "IX_cuentas_cliente_cliente_id",
                table: "cuentas_cliente");

            migrationBuilder.DropColumn(
                name: "apellido",
                table: "cuentas_cliente");

            migrationBuilder.DropColumn(
                name: "cliente_id",
                table: "cuentas_cliente");

            migrationBuilder.DropColumn(
                name: "foto_actualizada_en",
                table: "cuentas_cliente");

            migrationBuilder.DropColumn(
                name: "foto_clave",
                table: "cuentas_cliente");

            migrationBuilder.DropColumn(
                name: "localidad",
                table: "cuentas_cliente");

            migrationBuilder.DropColumn(
                name: "perfil_editado_en",
                table: "cuentas_cliente");

            migrationBuilder.DropColumn(
                name: "provincia",
                table: "cuentas_cliente");

            migrationBuilder.DropColumn(
                name: "telefono",
                table: "cuentas_cliente");

            migrationBuilder.DropColumn(
                name: "vinculada_en",
                table: "cuentas_cliente");
        }
    }
}
