using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GestionDeRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_roles_nombre",
                table: "roles");

            migrationBuilder.AlterColumn<string>(
                name: "nombre",
                table: "roles",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(80)",
                oldMaxLength: 80);

            migrationBuilder.AlterColumn<string>(
                name: "descripcion",
                table: "roles",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(300)",
                oldMaxLength: 300);

            migrationBuilder.AddColumn<string>(
                name: "nombre_normalizado",
                table: "roles",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            // xmin es una columna de sistema de PostgreSQL: ya existe en cada fila y no se puede ALTER TABLE.
            // El modelo lo mapea para usarlo como token de concurrencia; la migración no debe crearlo.

            // Backfill antes del índice único: los roles existentes (incluidos los configurables) deben quedar
            // con el mismo valor que produce Rol.NormalizarNombre.
            migrationBuilder.Sql(
                "UPDATE roles SET nombre_normalizado = translate(btrim(lower(nombre)), 'áéíóúüñ', 'aeiouun')");

            // Si hay choques, mejor fallar con un mensaje claro que crear un índice a medias.
            migrationBuilder.Sql("""
                DO $gestion_de_roles$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM roles
                        WHERE char_length(btrim(nombre)) < 2
                           OR char_length(btrim(nombre)) > 50
                           OR char_length(btrim(descripcion)) > 200
                    ) THEN
                        RAISE EXCEPTION 'Hay roles fuera de los límites de GestionDeRoles (nombre 2-50, descripción 200)';
                    END IF;

                    IF EXISTS (SELECT 1 FROM roles GROUP BY nombre_normalizado HAVING count(*) > 1) THEN
                        RAISE EXCEPTION 'Hay roles con el mismo nombre sin acentos ni mayúsculas; resolvé los duplicados antes de migrar';
                    END IF;
                END
                $gestion_de_roles$;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "nombre_normalizado",
                table: "roles",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50,
                oldNullable: true);

            migrationBuilder.InsertData(
                table: "permisos",
                columns: new[] { "codigo", "descripcion" },
                values: new object[] { "roles.gestionar", "Crear, renombrar y eliminar roles y cambiar sus permisos" });

            migrationBuilder.UpdateData(
                table: "roles",
                keyColumn: "id",
                keyValue: new Guid("0195a000-0000-7000-8000-000000000001"),
                column: "nombre_normalizado",
                value: "administrador");

            migrationBuilder.UpdateData(
                table: "roles",
                keyColumn: "id",
                keyValue: new Guid("0195a000-0000-7000-8000-000000000002"),
                column: "nombre_normalizado",
                value: "recepcion/ventas");

            migrationBuilder.UpdateData(
                table: "roles",
                keyColumn: "id",
                keyValue: new Guid("0195a000-0000-7000-8000-000000000003"),
                column: "nombre_normalizado",
                value: "tecnico");

            migrationBuilder.UpdateData(
                table: "roles",
                keyColumn: "id",
                keyValue: new Guid("0195a000-0000-7000-8000-000000000004"),
                column: "nombre_normalizado",
                value: "gestion");

            migrationBuilder.UpdateData(
                table: "roles",
                keyColumn: "id",
                keyValue: new Guid("0195a000-0000-7000-8000-000000000005"),
                column: "nombre_normalizado",
                value: "admin2");

            migrationBuilder.InsertData(
                table: "roles_permisos",
                columns: new[] { "permiso_codigo", "rol_id" },
                values: new object[] { "roles.gestionar", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.CreateIndex(
                name: "IX_roles_nombre_normalizado",
                table: "roles",
                column: "nombre_normalizado",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_roles_nombre_normalizado",
                table: "roles");

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "roles.gestionar", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "roles.gestionar");

            migrationBuilder.DropColumn(
                name: "nombre_normalizado",
                table: "roles");

            migrationBuilder.AlterColumn<string>(
                name: "nombre",
                table: "roles",
                type: "character varying(80)",
                maxLength: 80,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50);

            migrationBuilder.AlterColumn<string>(
                name: "descripcion",
                table: "roles",
                type: "character varying(300)",
                maxLength: 300,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.CreateIndex(
                name: "IX_roles_nombre",
                table: "roles",
                column: "nombre",
                unique: true);
        }
    }
}
