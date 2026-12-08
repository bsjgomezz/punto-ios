using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ComprasProveedoresYPermisosDeRepuestos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "compras_numero_seq");

            // Baja lógica de proveedores: los que ya existían quedan activos.
            migrationBuilder.AddColumn<bool>(
                name: "activo",
                table: "proveedores",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "nota",
                table: "proveedores",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "telefono",
                table: "proveedores",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "compras",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    local_id = table.Column<Guid>(type: "uuid", nullable: false),
                    numero = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    proveedor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    comprobante = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    nota = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    total = table.Column<decimal>(type: "numeric(16,2)", precision: 16, scale: 2, nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    registrada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    anulada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    anulada_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    motivo_anulacion = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    items = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_compras", x => x.id);
                    table.CheckConstraint("CK_compras_estado", "estado IN ('registrada', 'anulada')");
                    table.CheckConstraint("CK_compras_total", "total >= 0");
                    table.ForeignKey(
                        name: "FK_compras_locales_local_id",
                        column: x => x.local_id,
                        principalTable: "locales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_compras_proveedores_proveedor_id",
                        column: x => x.proveedor_id,
                        principalTable: "proveedores",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "permisos",
                columns: new[] { "codigo", "descripcion" },
                values: new object[,]
                {
                    { "compras.gestionar", "Registrar y anular compras a proveedores y cargar, editar y dar de baja proveedores" },
                    { "compras.ver", "Ver las compras a proveedores (con sus costos) y los proveedores" },
                    { "control.ver", "Ver el control del taller: tablero de trabajo, uso de repuestos e historial de stock" },
                    { "repuestos.gestionar", "Cargar y editar repuestos, sus variantes y fotos, y registrar sus movimientos de stock" },
                    { "repuestos.ver", "Ver los repuestos, su stock y sus movimientos (sin costos)" },
                    { "repuestos.ver_costos", "Ver y cargar el costo de los repuestos" }
                });

            migrationBuilder.InsertData(
                table: "roles_permisos",
                columns: new[] { "permiso_codigo", "rol_id" },
                values: new object[,]
                {
                    { "compras.gestionar", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "compras.ver", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "control.ver", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "repuestos.gestionar", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "repuestos.ver", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "repuestos.ver_costos", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "repuestos.ver", new Guid("0195a000-0000-7000-8000-000000000003") },
                    { "compras.gestionar", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "compras.ver", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "control.ver", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "repuestos.gestionar", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "repuestos.ver", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "repuestos.ver_costos", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "compras.gestionar", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "compras.ver", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "control.ver", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "repuestos.gestionar", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "repuestos.ver", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "repuestos.ver_costos", new Guid("0195a000-0000-7000-8000-000000000005") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_compras_local_id_fecha",
                table: "compras",
                columns: new[] { "local_id", "fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_compras_local_id_numero",
                table: "compras",
                columns: new[] { "local_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_compras_local_id_proveedor_id_fecha",
                table: "compras",
                columns: new[] { "local_id", "proveedor_id", "fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_compras_proveedor_id",
                table: "compras",
                column: "proveedor_id");

            // Migración de datos, una sola vez (no en el arranque): el rol "Gestión" que el dueño creó en su base recibe los
            // permisos nuevos. Se reconoce por el nombre normalizado (sin tildes, en minúsculas y sin espacios en los
            // extremos), sea cual sea su id; los roles no son por local, así que alcanza uno solo. Si ya los tiene (el rol de
            // sistema los recibe arriba por los datos sembrados) no se duplican. Si después se le quita alguno, no vuelve.
            migrationBuilder.Sql("""
                INSERT INTO roles_permisos (rol_id, permiso_codigo)
                SELECT r.id, p.codigo
                FROM roles r
                CROSS JOIN (VALUES
                    ('repuestos.ver'), ('repuestos.ver_costos'), ('repuestos.gestionar'),
                    ('compras.ver'), ('compras.gestionar'), ('control.ver')) AS p(codigo)
                WHERE r.nombre_normalizado = 'gestion'
                   OR lower(btrim(translate(r.nombre, 'ÁÉÍÓÚÜÀÈÌÒÙáéíóúüàèìòù', 'AEIOUUAEIOUaeiouuaeiou'))) = 'gestion'
                ON CONFLICT (rol_id, permiso_codigo) DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "compras");

            // Los permisos nuevos pueden estar en cualquier rol (la migración de datos o la pantalla de roles): se quitan
            // todos antes de borrar los permisos del catálogo.
            migrationBuilder.Sql("""
                DELETE FROM roles_permisos
                WHERE permiso_codigo IN
                    ('repuestos.ver', 'repuestos.ver_costos', 'repuestos.gestionar', 'compras.ver', 'compras.gestionar', 'control.ver');
                """);

            // Los movimientos de stock de tipo compra y anulacion_compra NO se borran (el stock es la suma de los
            // movimientos): quedan como historial con su motivo "Compra C-…".

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "compras.gestionar", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "compras.ver", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "control.ver", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "repuestos.gestionar", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "repuestos.ver", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "repuestos.ver_costos", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "repuestos.ver", new Guid("0195a000-0000-7000-8000-000000000003") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "compras.gestionar", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "compras.ver", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "control.ver", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "repuestos.gestionar", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "repuestos.ver", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "repuestos.ver_costos", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "compras.gestionar", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "compras.ver", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "control.ver", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "repuestos.gestionar", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "repuestos.ver", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "repuestos.ver_costos", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "compras.gestionar");

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "compras.ver");

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "control.ver");

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "repuestos.gestionar");

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "repuestos.ver");

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "repuestos.ver_costos");

            migrationBuilder.DropColumn(
                name: "activo",
                table: "proveedores");

            migrationBuilder.DropColumn(
                name: "nota",
                table: "proveedores");

            migrationBuilder.DropColumn(
                name: "telefono",
                table: "proveedores");

            migrationBuilder.DropSequence(
                name: "compras_numero_seq");
        }
    }
}
