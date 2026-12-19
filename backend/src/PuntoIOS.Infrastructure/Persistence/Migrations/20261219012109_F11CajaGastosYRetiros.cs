using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class F11CajaGastosYRetiros : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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
                    local_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cuenta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    abierta_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    abierta_por = table.Column<Guid>(type: "uuid", nullable: true),
                    efectivo_inicial = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    cerrada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cerrada_por = table.Column<Guid>(type: "uuid", nullable: true),
                    efectivo_contado = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    esperado = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    diferencia = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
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

            migrationBuilder.CreateIndex(
                name: "IX_movimientos_dinero_caja_id",
                table: "movimientos_dinero",
                column: "caja_id");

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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_movimientos_dinero_cajas_diarias_caja_id",
                table: "movimientos_dinero");

            migrationBuilder.DropTable(
                name: "cajas_diarias");

            migrationBuilder.DropIndex(
                name: "IX_movimientos_dinero_caja_id",
                table: "movimientos_dinero");

            migrationBuilder.DropColumn(
                name: "caja_id",
                table: "movimientos_dinero");
        }
    }
}
