using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VentaDeMostrador : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "ventas_mostrador_numero_seq");

            migrationBuilder.CreateTable(
                name: "ventas_mostrador",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    local_id = table.Column<Guid>(type: "uuid", nullable: false),
                    numero = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    total = table.Column<decimal>(type: "numeric(16,2)", precision: 16, scale: 2, nullable: false),
                    metodo_pago = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: true),
                    nota = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    registrada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    anulada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    anulada_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    motivo_anulacion = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    items = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ventas_mostrador", x => x.id);
                    table.CheckConstraint("CK_ventas_mostrador_estado", "estado IN ('registrada', 'anulada')");
                    table.CheckConstraint("CK_ventas_mostrador_metodo_pago", "metodo_pago IN ('efectivo', 'transferencia_bancaria', 'tarjeta_debito', 'tarjeta_credito')");
                    table.CheckConstraint("CK_ventas_mostrador_total", "total > 0");
                    table.ForeignKey(
                        name: "FK_ventas_mostrador_clientes_cliente_id",
                        column: x => x.cliente_id,
                        principalTable: "clientes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ventas_mostrador_locales_local_id",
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
                    { "ventas_mostrador.anular", "Anular una venta de mostrador con motivo (devuelve el stock; queda registrado)" },
                    { "ventas_mostrador.descuento", "Cobrar un ítem de una venta de mostrador por debajo de su precio de lista" },
                    { "ventas_mostrador.registrar", "Registrar ventas de mostrador de accesorios y repuestos y ver las ventas del local" }
                });

            migrationBuilder.InsertData(
                table: "roles_permisos",
                columns: new[] { "permiso_codigo", "rol_id" },
                values: new object[,]
                {
                    { "ventas_mostrador.anular", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "ventas_mostrador.descuento", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "ventas_mostrador.registrar", new Guid("0195a000-0000-7000-8000-000000000001") },
                    { "ventas_mostrador.registrar", new Guid("0195a000-0000-7000-8000-000000000002") },
                    { "ventas_mostrador.anular", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "ventas_mostrador.descuento", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "ventas_mostrador.registrar", new Guid("0195a000-0000-7000-8000-000000000004") },
                    { "ventas_mostrador.anular", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "ventas_mostrador.descuento", new Guid("0195a000-0000-7000-8000-000000000005") },
                    { "ventas_mostrador.registrar", new Guid("0195a000-0000-7000-8000-000000000005") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ventas_mostrador_cliente_id",
                table: "ventas_mostrador",
                column: "cliente_id");

            migrationBuilder.CreateIndex(
                name: "IX_ventas_mostrador_local_id_numero",
                table: "ventas_mostrador",
                columns: new[] { "local_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ventas_mostrador_local_id_registrada_en",
                table: "ventas_mostrador",
                columns: new[] { "local_id", "registrada_en" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Los permisos nuevos pueden estar también en roles creados a mano (pantalla de roles): se quitan de todos antes
            // de borrarlos del catálogo.
            migrationBuilder.Sql("""
                DELETE FROM roles_permisos
                WHERE permiso_codigo IN ('ventas_mostrador.registrar', 'ventas_mostrador.descuento', 'ventas_mostrador.anular');
                """);

            migrationBuilder.DropTable(
                name: "ventas_mostrador");

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "ventas_mostrador.anular", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "ventas_mostrador.descuento", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "ventas_mostrador.registrar", new Guid("0195a000-0000-7000-8000-000000000001") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "ventas_mostrador.registrar", new Guid("0195a000-0000-7000-8000-000000000002") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "ventas_mostrador.anular", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "ventas_mostrador.descuento", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "ventas_mostrador.registrar", new Guid("0195a000-0000-7000-8000-000000000004") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "ventas_mostrador.anular", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "ventas_mostrador.descuento", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "roles_permisos",
                keyColumns: new[] { "permiso_codigo", "rol_id" },
                keyValues: new object[] { "ventas_mostrador.registrar", new Guid("0195a000-0000-7000-8000-000000000005") });

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "ventas_mostrador.anular");

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "ventas_mostrador.descuento");

            migrationBuilder.DeleteData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "ventas_mostrador.registrar");

            migrationBuilder.DropSequence(
                name: "ventas_mostrador_numero_seq");
        }
    }
}
