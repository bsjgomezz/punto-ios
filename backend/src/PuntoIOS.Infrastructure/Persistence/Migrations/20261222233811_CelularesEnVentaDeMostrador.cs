using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// El mostrador vende celulares: <c>ventas_celular</c> suma la venta de mostrador que lo llevó y la fecha de anulación, y la
    /// unicidad por celular pasa a ser sobre las ventas sin anular. Las filas que ya había no cambian: quedan sin anular y sin
    /// venta de mostrador, y los ítems guardados ya cumplen la regla de "un accesorio o un celular".
    /// </summary>
    public partial class CelularesEnVentaDeMostrador : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ventas_celular_celular_id",
                table: "ventas_celular");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ventas_celular_un_origen",
                table: "ventas_celular");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "anulada_en",
                table: "ventas_celular",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "venta_mostrador_id",
                table: "ventas_celular",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ventas_mostrador_items",
                table: "ventas_mostrador",
                sql: "NOT jsonb_path_exists(items, '$[*] ? ((@.VarianteId != null && @.CelularId != null) || !(@.VarianteId != null || @.CelularId != null))')");

            migrationBuilder.CreateIndex(
                name: "IX_ventas_celular_celular_id",
                table: "ventas_celular",
                column: "celular_id",
                unique: true,
                filter: "anulada_en IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ventas_celular_venta_mostrador_id",
                table: "ventas_celular",
                column: "venta_mostrador_id");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ventas_celular_un_origen",
                table: "ventas_celular",
                sql: "num_nonnulls(reserva_id, pedido_id, venta_mostrador_id) <= 1");

            migrationBuilder.AddForeignKey(
                name: "FK_ventas_celular_ventas_mostrador_venta_mostrador_id",
                table: "ventas_celular",
                column: "venta_mostrador_id",
                principalTable: "ventas_mostrador",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Sin estas columnas una venta anulada volvería a contar y la plata de un celular se contaría dos veces.
            migrationBuilder.Sql(
                """
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM ventas_celular WHERE venta_mostrador_id IS NOT NULL) THEN
                        RAISE EXCEPTION 'Hay celulares vendidos en el mostrador: no se puede volver a la versión anterior sin perder esas ventas.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_ventas_celular_ventas_mostrador_venta_mostrador_id",
                table: "ventas_celular");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ventas_mostrador_items",
                table: "ventas_mostrador");

            migrationBuilder.DropIndex(
                name: "IX_ventas_celular_celular_id",
                table: "ventas_celular");

            migrationBuilder.DropIndex(
                name: "IX_ventas_celular_venta_mostrador_id",
                table: "ventas_celular");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ventas_celular_un_origen",
                table: "ventas_celular");

            migrationBuilder.DropColumn(
                name: "anulada_en",
                table: "ventas_celular");

            migrationBuilder.DropColumn(
                name: "venta_mostrador_id",
                table: "ventas_celular");

            migrationBuilder.CreateIndex(
                name: "IX_ventas_celular_celular_id",
                table: "ventas_celular",
                column: "celular_id",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ventas_celular_un_origen",
                table: "ventas_celular",
                sql: "pedido_id IS NULL OR reserva_id IS NULL");
        }
    }
}
