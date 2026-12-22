using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PagoPorTransferencia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "comprobantes",
                table: "pedidos_tienda",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "devuelto_en",
                table: "pedidos_tienda",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "devuelto_por_usuario_id",
                table: "pedidos_tienda",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "estado_de_pago",
                table: "pedidos_tienda",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "sin_pagar");

            migrationBuilder.AddColumn<string>(
                name: "forma_de_pago",
                table: "pedidos_tienda",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "whatsapp");

            migrationBuilder.AddColumn<string>(
                name: "medio_de_pago",
                table: "pedidos_tienda",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "pagado_en",
                table: "pedidos_tienda",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "pago_registrado_por_usuario_id",
                table: "pedidos_tienda",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "transferencia_alias",
                table: "locales",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "transferencia_banco",
                table: "locales",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "transferencia_cbu",
                table: "locales",
                type: "character varying(22)",
                maxLength: 22,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "transferencia_cuit",
                table: "locales",
                type: "character varying(11)",
                maxLength: 11,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "transferencia_titular",
                table: "locales",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.UpdateData(
                table: "locales",
                keyColumn: "id",
                keyValue: new Guid("0195a000-0000-7000-8000-0000000000a1"),
                columns: new[] { "transferencia_alias", "transferencia_banco", "transferencia_cbu", "transferencia_cuit", "transferencia_titular" },
                values: new object[] { null, null, null, null, null });

            migrationBuilder.InsertData(
                table: "permisos",
                columns: new[] { "codigo", "descripcion" },
                values: new object[] { "tienda.configurar", "Cargar los datos bancarios para cobrar los pedidos por transferencia" });

            migrationBuilder.InsertData(
                table: "roles_permisos",
                columns: new[] { "permiso_codigo", "rol_id" },
                values: new object[,]
                {
                    { "tienda.configurar", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "tienda.configurar", new Guid("0195a000-0000-7000-8000-000000000005") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_pedidos_tienda_local_id_estado_de_pago",
                table: "pedidos_tienda",
                columns: new[] { "local_id", "estado_de_pago" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_pedidos_tienda_estado_de_pago",
                table: "pedidos_tienda",
                sql: "estado_de_pago IN ('sin_pagar', 'informado', 'pagado', 'rechazado', 'a_devolver', 'devuelto')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_pedidos_tienda_forma_de_pago",
                table: "pedidos_tienda",
                sql: "forma_de_pago IN ('whatsapp', 'transferencia')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_pedidos_tienda_medio_de_pago",
                table: "pedidos_tienda",
                sql: "medio_de_pago IN ('transferencia', 'efectivo', 'otro')");

            // Los pedidos que ya existían se leen con la lista de comprobantes vacía.
            migrationBuilder.Sql("UPDATE pedidos_tienda SET comprobantes = '[]' WHERE comprobantes IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_pedidos_tienda_local_id_estado_de_pago",
                table: "pedidos_tienda");

            migrationBuilder.DropCheckConstraint(
                name: "CK_pedidos_tienda_estado_de_pago",
                table: "pedidos_tienda");

            migrationBuilder.DropCheckConstraint(
                name: "CK_pedidos_tienda_forma_de_pago",
                table: "pedidos_tienda");

            migrationBuilder.DropCheckConstraint(
                name: "CK_pedidos_tienda_medio_de_pago",
                table: "pedidos_tienda");

            // Lo puede tener cualquier rol (se asigna desde la pantalla de roles).
            migrationBuilder.Sql("DELETE FROM roles_permisos WHERE permiso_codigo = 'tienda.configurar' AND rol_id NOT IN ('0195a000-0000-7000-8000-000000000001', '0195a000-0000-7000-8000-000000000005');");

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "tienda.configurar", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "tienda.configurar", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "tienda.configurar");

            migrationBuilder.DropColumn(
                name: "comprobantes",
                table: "pedidos_tienda");

            migrationBuilder.DropColumn(
                name: "devuelto_en",
                table: "pedidos_tienda");

            migrationBuilder.DropColumn(
                name: "devuelto_por_usuario_id",
                table: "pedidos_tienda");

            migrationBuilder.DropColumn(
                name: "estado_de_pago",
                table: "pedidos_tienda");

            migrationBuilder.DropColumn(
                name: "forma_de_pago",
                table: "pedidos_tienda");

            migrationBuilder.DropColumn(
                name: "medio_de_pago",
                table: "pedidos_tienda");

            migrationBuilder.DropColumn(
                name: "pagado_en",
                table: "pedidos_tienda");

            migrationBuilder.DropColumn(
                name: "pago_registrado_por_usuario_id",
                table: "pedidos_tienda");

            migrationBuilder.DropColumn(
                name: "transferencia_alias",
                table: "locales");

            migrationBuilder.DropColumn(
                name: "transferencia_banco",
                table: "locales");

            migrationBuilder.DropColumn(
                name: "transferencia_cbu",
                table: "locales");

            migrationBuilder.DropColumn(
                name: "transferencia_cuit",
                table: "locales");

            migrationBuilder.DropColumn(
                name: "transferencia_titular",
                table: "locales");
        }
    }
}
