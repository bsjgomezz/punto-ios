using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PuntoIOS.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Costo en las líneas de venta (ADR-0002): cada ítem de <c>ventas_mostrador.items</c> y de <c>pedidos_tienda.items</c>
    /// (JSON) suma <c>CostoUnitario</c> (nullable), la copia del costo de la variante al vender o al entregar. El esquema
    /// no cambia (las columnas JSON ya existen); esta migración solo rellena el histórico.
    /// <para>
    /// <b>Histórico aproximado:</b> las ventas de mostrador y los pedidos web ENTREGADOS anteriores reciben el costo
    /// promedio ACTUAL de su variante (el de hoy, no el del día de la venta), y solo donde la variante tiene costo; si no
    /// tiene, el ítem queda sin costo (null) y el resumen lo sigue advirtiendo (<c>costo_faltante</c>). Un ítem que ya
    /// tiene costo no se toca (la migración se puede repetir sin efecto). Los pedidos no entregados no se tocan: copian el
    /// costo al entregarse.
    /// </para>
    /// </summary>
    public partial class CostoEnLineasDeVenta : Migration
    {
        /// <summary>
        /// Rellena <c>CostoUnitario</c> en los ítems de la tabla con el costo de su variante (del mismo local), donde la
        /// variante tiene costo y el ítem todavía no lo tiene; solo reescribe las filas que cambian.
        /// </summary>
        public static string RellenarSql(string tabla, string condicion) => $"""
            UPDATE {tabla} AS v
            SET items = (
                SELECT jsonb_agg(
                    CASE
                        WHEN vp.costo IS NOT NULL AND jsonb_typeof(e.item -> 'CostoUnitario') IS DISTINCT FROM 'number'
                            THEN e.item || jsonb_build_object('CostoUnitario', vp.costo)
                        ELSE e.item
                    END
                    ORDER BY e.orden)
                FROM jsonb_array_elements(v.items) WITH ORDINALITY AS e(item, orden)
                LEFT JOIN variantes_producto AS vp
                    ON vp.id = (e.item ->> 'VarianteId')::uuid AND vp.local_id = v.local_id
            )
            WHERE v.items IS NOT NULL
              AND {condicion}
              AND EXISTS (
                  SELECT 1
                  FROM jsonb_array_elements(v.items) AS e(item)
                  JOIN variantes_producto AS vp
                      ON vp.id = (e.item ->> 'VarianteId')::uuid AND vp.local_id = v.local_id
                  WHERE vp.costo IS NOT NULL
                    AND jsonb_typeof(e.item -> 'CostoUnitario') IS DISTINCT FROM 'number');
            """;

        /// <summary>Quita <c>CostoUnitario</c> de los ítems de la tabla (el modelo anterior no lo conoce).</summary>
        private static string QuitarSql(string tabla) => $"""
            UPDATE {tabla} AS v
            SET items = (
                SELECT jsonb_agg(e.item - 'CostoUnitario' ORDER BY e.orden)
                FROM jsonb_array_elements(v.items) WITH ORDINALITY AS e(item, orden)
            )
            WHERE v.items IS NOT NULL
              AND EXISTS (SELECT 1 FROM jsonb_array_elements(v.items) AS e(item) WHERE e.item ? 'CostoUnitario');
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RellenarSql("ventas_mostrador", "TRUE"));
            migrationBuilder.Sql(RellenarSql("pedidos_tienda", "v.estado = 'entregado'"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Solo para volver atrás el esquema: se pierden también los costos copiados por las ventas nuevas.
            migrationBuilder.Sql(QuitarSql("ventas_mostrador"));
            migrationBuilder.Sql(QuitarSql("pedidos_tienda"));
        }
    }
}
