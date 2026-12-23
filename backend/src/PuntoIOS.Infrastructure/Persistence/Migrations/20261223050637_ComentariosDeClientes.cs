using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ComentariosDeClientes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "comentarios_cliente",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    local_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    referencia_id = table.Column<Guid>(type: "uuid", nullable: false),
                    numero = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    titulo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    equipo = table.Column<string>(type: "character varying(151)", maxLength: 151, nullable: true),
                    cuenta_cliente_id = table.Column<Guid>(type: "uuid", nullable: true),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: true),
                    nombre = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    estrellas = table.Column<int>(type: "integer", nullable: false),
                    texto = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    texto_busqueda = table.Column<string>(type: "text", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    borrado_por_el_cliente_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    quitado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    quitado_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_comentarios_cliente", x => x.id);
                    table.CheckConstraint("CK_comentarios_cliente_equipo", "equipo IS NULL OR tipo = 'reparacion'");
                    table.CheckConstraint("CK_comentarios_cliente_estrellas", "estrellas BETWEEN 1 AND 5");
                    table.CheckConstraint("CK_comentarios_cliente_tipo", "tipo IN ('reparacion', 'pedido', 'venta', 'celular')");
                    table.CheckConstraint("CK_comentarios_cliente_una_baja", "borrado_por_el_cliente_en IS NULL OR quitado_en IS NULL");
                    table.ForeignKey(
                        name: "FK_comentarios_cliente_clientes_cliente_id",
                        column: x => x.cliente_id,
                        principalTable: "clientes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_comentarios_cliente_cuentas_cliente_cuenta_cliente_id",
                        column: x => x.cuenta_cliente_id,
                        principalTable: "cuentas_cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_comentarios_cliente_locales_local_id",
                        column: x => x.local_id,
                        principalTable: "locales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "permisos",
                columns: new[] { "codigo", "descripcion" },
                values: new object[] { "comentarios.gestionar", "Ver los comentarios de los clientes y borrarlos" });

            migrationBuilder.InsertData(
                table: "roles_permisos",
                columns: new[] { "permiso_codigo", "rol_id" },
                values: new object[,]
                {
                    { "comentarios.gestionar", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "comentarios.gestionar", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "comentarios.gestionar", new Guid("0195a000-0000-7000-8000-000000000005") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_comentarios_cliente_cliente_id_creado_en",
                table: "comentarios_cliente",
                columns: new[] { "cliente_id", "creado_en" });

            migrationBuilder.CreateIndex(
                name: "IX_comentarios_cliente_cuenta_cliente_id_creado_en",
                table: "comentarios_cliente",
                columns: new[] { "cuenta_cliente_id", "creado_en" });

            migrationBuilder.CreateIndex(
                name: "IX_comentarios_cliente_local_id_creado_en",
                table: "comentarios_cliente",
                columns: new[] { "local_id", "creado_en" });

            migrationBuilder.CreateIndex(
                name: "IX_comentarios_cliente_uno_por_compra",
                table: "comentarios_cliente",
                columns: new[] { "local_id", "tipo", "referencia_id" },
                unique: true,
                filter: "borrado_por_el_cliente_en IS NULL");

            // Los roles creados a mano que ya configuran la tienda (tienda.configurar) y un "Gestión" propio reciben el permiso una
            // sola vez. No corre en el arranque: si el dueño después se lo quita, no vuelve.
            migrationBuilder.Sql("""
                INSERT INTO roles_permisos (rol_id, permiso_codigo)
                SELECT r.id, 'comentarios.gestionar'
                FROM roles r
                WHERE r.nombre_normalizado = 'gestion'
                   OR lower(btrim(translate(r.nombre, 'ÁÉÍÓÚÜÀÈÌÒÙáéíóúüàèìòù', 'AEIOUUAEIOUaeiouuaeiou'))) = 'gestion'
                   OR EXISTS (
                       SELECT 1 FROM roles_permisos rp WHERE rp.rol_id = r.id AND rp.permiso_codigo = 'tienda.configurar')
                ON CONFLICT (rol_id, permiso_codigo) DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "comentarios_cliente");

            // Lo puede tener cualquier rol (la migración de datos o la pantalla de roles).
            migrationBuilder.Sql("DELETE FROM roles_permisos WHERE permiso_codigo = 'comentarios.gestionar' AND rol_id NOT IN ('0195a000-0000-7000-8000-000000000001', '0195a000-0000-7000-8000-000000000004', '0195a000-0000-7000-8000-000000000005');");

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "comentarios.gestionar", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "comentarios.gestionar", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "comentarios.gestionar", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "comentarios.gestionar");
        }
    }
}
