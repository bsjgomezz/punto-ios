using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PlanCanje : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "canjes_numero_seq");

            migrationBuilder.CreateTable(
                name: "solicitudes_canje",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    local_id = table.Column<Guid>(type: "uuid", nullable: false),
                    numero = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    cuenta_cliente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: true),
                    nombre_cliente = table.Column<string>(type: "character varying(170)", maxLength: 170, nullable: false),
                    telefono_cliente = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    celular_interes_id = table.Column<Guid>(type: "uuid", nullable: true),
                    celular_interes_nombre = table.Column<string>(type: "character varying(182)", maxLength: 182, nullable: true),
                    modelo = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    almacenamiento = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    porcentaje_bateria = table.Column<int>(type: "integer", nullable: false),
                    imei = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    sin_historial_de_piezas = table.Column<bool>(type: "boolean", nullable: false),
                    comentario = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    plazo_vigente_hasta = table.Column<DateOnly>(type: "date", nullable: true),
                    motivo_cierre = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    nota_cierre = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    cerrada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cerrada_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    cancelada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    creada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actualizada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    texto_busqueda = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    imagenes = table.Column<string>(type: "jsonb", nullable: true),
                    ofertas = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_solicitudes_canje", x => x.id);
                    table.CheckConstraint("CK_solicitudes_canje_estado", "estado IN ('nueva', 'cotizada', 'aceptada', 'rechazada', 'cerrada', 'cancelada')");
                    table.CheckConstraint("CK_solicitudes_canje_porcentaje_bateria", "porcentaje_bateria >= 0 AND porcentaje_bateria <= 100");
                    table.ForeignKey(
                        name: "FK_solicitudes_canje_clientes_cliente_id",
                        column: x => x.cliente_id,
                        principalTable: "clientes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_solicitudes_canje_cuentas_cliente_cuenta_cliente_id",
                        column: x => x.cuenta_cliente_id,
                        principalTable: "cuentas_cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_solicitudes_canje_locales_local_id",
                        column: x => x.local_id,
                        principalTable: "locales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "permisos",
                columns: new[] { "codigo", "descripcion" },
                values: new object[,]
                {
                    { "canjes.gestionar", "Cargar ofertas y cerrar solicitudes de canje" },
                    { "canjes.ver", "Ver las solicitudes de canje" }
                });

            migrationBuilder.InsertData(
                table: "roles_permisos",
                columns: new[] { "permiso_codigo", "rol_id" },
                values: new object[,]
                {
                    { "canjes.gestionar", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "canjes.ver", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "canjes.gestionar", new Guid("0195a000-0000-7000-8000-000000000002") },
                    { "canjes.ver", new Guid("0195a000-0000-7000-8000-000000000002") },
                    { "canjes.gestionar", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "canjes.ver", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "canjes.gestionar", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "canjes.ver", new Guid("0195a000-0000-7000-8000-000000000005") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_solicitudes_canje_cliente_id",
                table: "solicitudes_canje",
                column: "cliente_id");

            migrationBuilder.CreateIndex(
                name: "IX_solicitudes_canje_cuenta_cliente_id_creada_en",
                table: "solicitudes_canje",
                columns: new[] { "cuenta_cliente_id", "creada_en" });

            migrationBuilder.CreateIndex(
                name: "IX_solicitudes_canje_local_id_estado_actualizada_en",
                table: "solicitudes_canje",
                columns: new[] { "local_id", "estado", "actualizada_en" });

            migrationBuilder.CreateIndex(
                name: "IX_solicitudes_canje_local_id_numero",
                table: "solicitudes_canje",
                columns: new[] { "local_id", "numero" },
                unique: true);

            // Un rol "Gestión" creado a mano (no el de sistema) recibe los permisos de canje una sola vez. No corre en el
            // arranque: si el dueño después se los quita, no vuelven.
            migrationBuilder.Sql("""
                INSERT INTO roles_permisos (rol_id, permiso_codigo)
                SELECT r.id, p.codigo
                FROM roles r
                CROSS JOIN (VALUES ('canjes.ver'), ('canjes.gestionar')) AS p(codigo)
                WHERE r.nombre_normalizado = 'gestion'
                   OR lower(btrim(translate(r.nombre, 'ÁÉÍÓÚÜÀÈÌÒÙáéíóúüàèìòù', 'AEIOUUAEIOUaeiouuaeiou'))) = 'gestion'
                ON CONFLICT (rol_id, permiso_codigo) DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "solicitudes_canje");

            // Los puede tener cualquier rol (la migración de datos o la pantalla de roles).
            migrationBuilder.Sql("DELETE FROM roles_permisos WHERE permiso_codigo IN ('canjes.ver', 'canjes.gestionar') AND rol_id NOT IN ('0195a000-0000-7000-8000-000000000001', '0195a000-0000-7000-8000-000000000002', '0195a000-0000-7000-8000-000000000004', '0195a000-0000-7000-8000-000000000005');");

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "canjes.gestionar", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "canjes.ver", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "canjes.gestionar", new Guid("0195a000-0000-7000-8000-000000000002") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "canjes.ver", new Guid("0195a000-0000-7000-8000-000000000002") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "canjes.gestionar", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "canjes.ver", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "canjes.gestionar", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "canjes.ver", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "canjes.gestionar");

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "canjes.ver");

            migrationBuilder.DropSequence(
                name: "canjes_numero_seq");
        }
    }
}
