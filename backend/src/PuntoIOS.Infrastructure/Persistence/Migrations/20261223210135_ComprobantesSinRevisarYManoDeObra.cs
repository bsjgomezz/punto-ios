using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ComprobantesSinRevisarYManoDeObra : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "celulares_liberados_en",
                table: "pedidos_tienda",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<List<Guid>>(
                name: "celulares_sin_apartar",
                table: "pedidos_tienda",
                type: "uuid[]",
                nullable: false,
                defaultValueSql: "'{}'::uuid[]");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "recordatorio_de_comprobante_en",
                table: "pedidos_tienda",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "presupuestos.ajustes",
                column: "descripcion",
                value: "Cambiar el multiplicador de los repuestos y la mano de obra base (con \"Cambiar la mano de obra\") mientras no estén bloqueados");

            migrationBuilder.InsertData(
                table: "permisos",
                columns: new[] { "codigo", "descripcion" },
                values: new object[] { "presupuestos.mano_de_obra", "Cambiar la mano de obra del presupuesto" });

            migrationBuilder.InsertData(
                table: "roles_permisos",
                columns: new[] { "permiso_codigo", "rol_id" },
                values: new object[,]
                {
                    { "presupuestos.mano_de_obra", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "presupuestos.mano_de_obra", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "presupuestos.mano_de_obra", new Guid("0195a000-0000-7000-8000-000000000005") }
                });

            // Todo rol que hoy arma presupuestos lo recibe una sola vez, también los creados a mano: hasta ahora la mano de obra la
            // escribían ellos. Recepción y Técnico van por acá (y no con los de arriba) por si el dueño les sacó los presupuestos. No
            // corre en el arranque: si el Administrador después se lo quita a un rol, no vuelve.
            migrationBuilder.Sql("""
                INSERT INTO roles_permisos (rol_id, permiso_codigo)
                SELECT rol_id, 'presupuestos.mano_de_obra'
                FROM roles_permisos
                WHERE permiso_codigo = 'presupuestos.gestionar'
                ON CONFLICT (rol_id, permiso_codigo) DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Lo puede tener cualquier rol (por la migración o por la pantalla).
            migrationBuilder.Sql("DELETE FROM roles_permisos WHERE permiso_codigo = 'presupuestos.mano_de_obra';");

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "presupuestos.mano_de_obra", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "presupuestos.mano_de_obra", new Guid("0195a000-0000-7000-8000-000000000002") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "presupuestos.mano_de_obra", new Guid("0195a000-0000-7000-8000-000000000003") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "presupuestos.mano_de_obra", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "presupuestos.mano_de_obra", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "presupuestos.mano_de_obra");

            migrationBuilder.DropColumn(
                name: "celulares_liberados_en",
                table: "pedidos_tienda");

            migrationBuilder.DropColumn(
                name: "celulares_sin_apartar",
                table: "pedidos_tienda");

            migrationBuilder.DropColumn(
                name: "recordatorio_de_comprobante_en",
                table: "pedidos_tienda");

            migrationBuilder.UpdateData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "presupuestos.ajustes",
                column: "descripcion",
                value: "Cambiar el multiplicador de los repuestos y la mano de obra del presupuesto mientras no estén bloqueados");
        }
    }
}
