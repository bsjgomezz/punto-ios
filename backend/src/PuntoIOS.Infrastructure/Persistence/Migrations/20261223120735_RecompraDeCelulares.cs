using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RecompraDeCelulares : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Solo afloja la regla (un vendido deja de contar): lo que ya había la cumple siempre y no se toca ninguna fila.
            migrationBuilder.DropIndex(
                name: "IX_celulares_en_venta_local_id_imei",
                table: "celulares_en_venta");

            migrationBuilder.CreateIndex(
                name: "IX_celulares_en_venta_local_id_imei",
                table: "celulares_en_venta",
                columns: new[] { "local_id", "imei" },
                unique: true,
                filter: "estado NOT IN ('archivado', 'vendido')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // La regla de antes no admite el mismo IMEI en un vendido y en otra ficha.
            migrationBuilder.Sql(
                """
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM celulares_en_venta WHERE estado <> 'archivado' GROUP BY local_id, imei HAVING count(*) > 1) THEN
                        RAISE EXCEPTION 'Hay celulares vendidos que se volvieron a cargar con el mismo IMEI: no se puede volver a la versión anterior sin archivar una de las dos fichas.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropIndex(
                name: "IX_celulares_en_venta_local_id_imei",
                table: "celulares_en_venta");

            migrationBuilder.CreateIndex(
                name: "IX_celulares_en_venta_local_id_imei",
                table: "celulares_en_venta",
                columns: new[] { "local_id", "imei" },
                unique: true,
                filter: "estado <> 'archivado'");
        }
    }
}
