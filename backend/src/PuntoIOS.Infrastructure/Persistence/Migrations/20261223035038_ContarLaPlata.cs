using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ContarLaPlata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_movimientos_dinero_cajas_diarias_caja_id",
                table: "movimientos_dinero");

            migrationBuilder.DropTable(
                name: "cajas_diarias");

            migrationBuilder.DropIndex(
                name: "IX_movimientos_dinero_caja_id",
                table: "movimientos_dinero");

            migrationBuilder.DropIndex(
                name: "IX_movimientos_dinero_cuenta_id",
                table: "movimientos_dinero");

            migrationBuilder.DropCheckConstraint(
                name: "CK_movimientos_dinero_origen",
                table: "movimientos_dinero");

            migrationBuilder.DropColumn(
                name: "caja_id",
                table: "movimientos_dinero");

            migrationBuilder.CreateSequence(
                name: "movimientos_dinero_orden_seq");

            migrationBuilder.AddColumn<long>(
                name: "orden",
                table: "movimientos_dinero",
                type: "bigint",
                nullable: false,
                defaultValueSql: "nextval('movimientos_dinero_orden_seq')");

            migrationBuilder.CreateTable(
                name: "conteos_de_efectivo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    local_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cuenta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    orden = table.Column<long>(type: "bigint", nullable: false, defaultValueSql: "nextval('movimientos_dinero_orden_seq')"),
                    esperado = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    contado = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    diferencia = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    es_inicial = table.Column<bool>(type: "boolean", nullable: false),
                    nota = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    fecha = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_conteos_de_efectivo", x => x.id);
                    table.CheckConstraint("CK_conteos_de_efectivo_contado", "contado >= 0");
                    table.CheckConstraint("CK_conteos_de_efectivo_diferencia", "diferencia = contado - esperado");
                    table.ForeignKey(
                        name: "FK_conteos_de_efectivo_cuentas_dinero_cuenta_id",
                        column: x => x.cuenta_id,
                        principalTable: "cuentas_dinero",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_conteos_de_efectivo_locales_local_id",
                        column: x => x.local_id,
                        principalTable: "locales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.UpdateData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "caja.operar",
                column: "descripcion",
                value: "Ver el efectivo del local y contar la plata");

            migrationBuilder.CreateIndex(
                name: "IX_movimientos_dinero_cuenta_id_orden",
                table: "movimientos_dinero",
                columns: new[] { "cuenta_id", "orden" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_movimientos_dinero_origen",
                table: "movimientos_dinero",
                sql: "origen IN ('reparacion','sena','venta_celular','mostrador','pedido_web','compra','gasto','retiro','transferencia','cierre','efectivo_inicial')");

            migrationBuilder.CreateIndex(
                name: "IX_conteos_de_efectivo_cuenta_id_orden",
                table: "conteos_de_efectivo",
                columns: new[] { "cuenta_id", "orden" });

            migrationBuilder.CreateIndex(
                name: "IX_conteos_de_efectivo_local_id_orden",
                table: "conteos_de_efectivo",
                columns: new[] { "local_id", "orden" });

            migrationBuilder.CreateIndex(
                name: "IX_conteos_de_efectivo_un_inicial_por_cuenta",
                table: "conteos_de_efectivo",
                column: "cuenta_id",
                unique: true,
                filter: "es_inicial");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "conteos_de_efectivo");

            migrationBuilder.DropIndex(
                name: "IX_movimientos_dinero_cuenta_id_orden",
                table: "movimientos_dinero");

            migrationBuilder.DropCheckConstraint(
                name: "CK_movimientos_dinero_origen",
                table: "movimientos_dinero");

            migrationBuilder.DropColumn(
                name: "orden",
                table: "movimientos_dinero");

            migrationBuilder.DropSequence(
                name: "movimientos_dinero_orden_seq");

            migrationBuilder.AddColumn<Guid>(
                name: "caja_id",
                table: "movimientos_dinero",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "cajas_diarias",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    abierta_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    abierta_por = table.Column<Guid>(type: "uuid", nullable: true),
                    cerrada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cerrada_por = table.Column<Guid>(type: "uuid", nullable: true),
                    cuenta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    diferencia = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    efectivo_contado = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    efectivo_inicial = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    esperado = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    local_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nota_cierre = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cajas_diarias", x => x.id);
                    table.CheckConstraint("CK_cajas_diarias_cierre", "(estado = 'abierta' AND cerrada_en IS NULL AND efectivo_contado IS NULL AND esperado IS NULL AND diferencia IS NULL) OR (estado = 'cerrada' AND cerrada_en IS NOT NULL AND efectivo_contado IS NOT NULL AND esperado IS NOT NULL AND diferencia IS NOT NULL)");
                    table.CheckConstraint("CK_cajas_diarias_efectivo_contado", "efectivo_contado IS NULL OR efectivo_contado >= 0");
                    table.CheckConstraint("CK_cajas_diarias_efectivo_inicial", "efectivo_inicial >= 0");
                    table.CheckConstraint("CK_cajas_diarias_estado", "estado IN ('abierta','cerrada')");
                    table.ForeignKey(
                        name: "FK_cajas_diarias_cuentas_dinero_cuenta_id",
                        column: x => x.cuenta_id,
                        principalTable: "cuentas_dinero",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cajas_diarias_locales_local_id",
                        column: x => x.local_id,
                        principalTable: "locales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.UpdateData(
                table: "permisos",
                keyColumn: "codigo",
                keyValue: "caja.operar",
                column: "descripcion",
                value: "Abrir y cerrar la caja diaria del local");

            migrationBuilder.CreateIndex(
                name: "IX_movimientos_dinero_caja_id",
                table: "movimientos_dinero",
                column: "caja_id");

            migrationBuilder.CreateIndex(
                name: "IX_movimientos_dinero_cuenta_id",
                table: "movimientos_dinero",
                column: "cuenta_id");

            // Vuelve la regla anterior solo para las filas nuevas: NOT VALID no revisa el efectivo inicial ya anotado, que no se
            // puede borrar ni cambiar. Las cajas vuelven vacías.
            migrationBuilder.Sql("""
                ALTER TABLE movimientos_dinero ADD CONSTRAINT "CK_movimientos_dinero_origen"
                CHECK (origen IN ('reparacion','sena','venta_celular','mostrador','pedido_web','compra','gasto','retiro','transferencia','cierre')) NOT VALID;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_cajas_diarias_cuenta_id",
                table: "cajas_diarias",
                column: "cuenta_id");

            migrationBuilder.CreateIndex(
                name: "IX_cajas_diarias_local_id_abierta_en",
                table: "cajas_diarias",
                columns: new[] { "local_id", "abierta_en" });

            migrationBuilder.CreateIndex(
                name: "IX_cajas_diarias_local_id_cerrada_en",
                table: "cajas_diarias",
                columns: new[] { "local_id", "cerrada_en" });

            migrationBuilder.CreateIndex(
                name: "IX_cajas_diarias_una_abierta_por_local",
                table: "cajas_diarias",
                column: "local_id",
                unique: true,
                filter: "estado = 'abierta'");

            migrationBuilder.AddForeignKey(
                name: "FK_movimientos_dinero_cajas_diarias_caja_id",
                table: "movimientos_dinero",
                column: "caja_id",
                principalTable: "cajas_diarias",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
