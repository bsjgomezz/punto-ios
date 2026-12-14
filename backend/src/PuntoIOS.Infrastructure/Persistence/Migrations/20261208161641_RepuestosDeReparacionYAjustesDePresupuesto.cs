using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RepuestosDeReparacionYAjustesDePresupuesto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ajustes_presupuesto",
                columns: table => new
                {
                    local_id = table.Column<Guid>(type: "uuid", nullable: false),
                    multiplicador_repuesto = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: false),
                    mano_de_obra_base = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    bloqueado = table.Column<bool>(type: "boolean", nullable: false),
                    actualizado_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actualizado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ajustes_presupuesto", x => x.local_id);
                    table.ForeignKey(
                        name: "FK_ajustes_presupuesto_locales_local_id",
                        column: x => x.local_id,
                        principalTable: "locales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ajustes_presupuesto_usuarios_actualizado_por_usuario_id",
                        column: x => x.actualizado_por_usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reservas_repuesto",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    local_id = table.Column<Guid>(type: "uuid", nullable: false),
                    orden_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_presupuesto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    variante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    producto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    descripcion = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    cantidad = table.Column<int>(type: "integer", nullable: false),
                    cantidad_reservada = table.Column<int>(type: "integer", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    creada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    cerrada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reservas_repuesto", x => x.id);
                    table.ForeignKey(
                        name: "FK_reservas_repuesto_locales_local_id",
                        column: x => x.local_id,
                        principalTable: "locales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_reservas_repuesto_ordenes_reparacion_orden_id",
                        column: x => x.orden_id,
                        principalTable: "ordenes_reparacion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_reservas_repuesto_variantes_producto_variante_id",
                        column: x => x.variante_id,
                        principalTable: "variantes_producto",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_reservas_repuesto_versiones_presupuesto_version_presupuesto~",
                        column: x => x.version_presupuesto_id,
                        principalTable: "versiones_presupuesto",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "permisos",
                columns: new[] { "codigo", "descripcion" },
                values: new object[,]
                {
                    { "presupuestos.ajustes", "Cambiar el multiplicador de los repuestos y la mano de obra del presupuesto mientras no estén bloqueados" },
                    { "presupuestos.ajustes_bloquear", "Bloquear o desbloquear los montos del presupuesto y cambiarlos siempre (queda registrado)" }
                });

            migrationBuilder.InsertData(
                table: "roles_permisos",
                columns: new[] { "permiso_codigo", "rol_id" },
                values: new object[,]
                {
                    { "presupuestos.ajustes", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "presupuestos.ajustes_bloquear", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "presupuestos.ajustes", new Guid("0195a000-0000-7000-8000-000000000003") },
                    { "presupuestos.ajustes", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "presupuestos.ajustes_bloquear", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "presupuestos.ajustes", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "presupuestos.ajustes_bloquear", new Guid("0195a000-0000-7000-8000-000000000005") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ajustes_presupuesto_actualizado_por_usuario_id",
                table: "ajustes_presupuesto",
                column: "actualizado_por_usuario_id");

            migrationBuilder.CreateIndex(
                name: "IX_reservas_repuesto_local_id_orden_id_estado",
                table: "reservas_repuesto",
                columns: new[] { "local_id", "orden_id", "estado" });

            migrationBuilder.CreateIndex(
                name: "IX_reservas_repuesto_local_id_variante_id_estado",
                table: "reservas_repuesto",
                columns: new[] { "local_id", "variante_id", "estado" });

            migrationBuilder.CreateIndex(
                name: "IX_reservas_repuesto_orden_id",
                table: "reservas_repuesto",
                column: "orden_id");

            migrationBuilder.CreateIndex(
                name: "IX_reservas_repuesto_variante_id",
                table: "reservas_repuesto",
                column: "variante_id");

            migrationBuilder.CreateIndex(
                name: "IX_reservas_repuesto_version_presupuesto_id",
                table: "reservas_repuesto",
                column: "version_presupuesto_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ajustes_presupuesto");

            migrationBuilder.DropTable(
                name: "reservas_repuesto");

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "presupuestos.ajustes", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "presupuestos.ajustes_bloquear", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "presupuestos.ajustes", new Guid("0195a000-0000-7000-8000-000000000003") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "presupuestos.ajustes", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "presupuestos.ajustes_bloquear", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "presupuestos.ajustes", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "presupuestos.ajustes_bloquear", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "presupuestos.ajustes");

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "presupuestos.ajustes_bloquear");
        }
    }
}
