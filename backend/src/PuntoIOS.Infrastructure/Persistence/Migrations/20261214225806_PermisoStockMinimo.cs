using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PermisoStockMinimo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "permisos",
                columns: new[] { "codigo", "descripcion" },
                values: new object[] { "accesorios.stock_minimo", "Ver y cambiar el stock mínimo de accesorios y repuestos (sin el permiso solo se ve si hay stock bajo)" });

            migrationBuilder.InsertData(
                table: "roles_permisos",
                columns: new[] { "permiso_codigo", "rol_id" },
                values: new object[,]
                {
                    { "accesorios.stock_minimo", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "accesorios.stock_minimo", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "accesorios.stock_minimo", new Guid("0195a000-0000-7000-8000-000000000005") }
                });

            // Como en ComprasProveedoresYPermisosDeRepuestos: el rol "Gestión" que el dueño creó a mano (sea cual sea su
            // id) también puede configurar el stock mínimo. Recepción/Ventas y Técnico no: solo ven si hay stock bajo.
            migrationBuilder.Sql("""
                INSERT INTO roles_permisos (rol_id, permiso_codigo)
                SELECT r.id, 'accesorios.stock_minimo'
                FROM roles r
                WHERE r.nombre_normalizado = 'gestion'
                   OR lower(btrim(translate(r.nombre, 'ÁÉÍÓÚÜÀÈÌÒÙáéíóúüàèìòù', 'AEIOUUAEIOUaeiouuaeiou'))) = 'gestion'
                ON CONFLICT (rol_id, permiso_codigo) DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Lo puede tener cualquier rol (la migración de datos o la pantalla de roles).
            migrationBuilder.Sql("DELETE FROM roles_permisos WHERE permiso_codigo = 'accesorios.stock_minimo' AND rol_id NOT IN ('0195a000-0000-7000-8000-000000000001', '0195a000-0000-7000-8000-000000000004', '0195a000-0000-7000-8000-000000000005');");

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "accesorios.stock_minimo", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "accesorios.stock_minimo", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "accesorios.stock_minimo", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "accesorios.stock_minimo");
        }
    }
}
